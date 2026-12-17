// Comunicacion con los equipos a traves del tunel TCP de RustDesk.
const net = require('net');
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { spawn } = require('child_process');

const REMOTO = 8771;
// Claves de cada equipo. Van aparte de panel.json porque ese se envia al navegador.
const CLAVES = path.join(__dirname, 'data', 'claves.json');
const PEERS = path.join(process.env.APPDATA || '', 'RustDesk', 'config', 'peers');
const RUSTDESK = path.join(process.env.ProgramFiles || '', 'RustDesk', 'rustdesk.exe');

const claves = () => (fs.existsSync(CLAVES) ? JSON.parse(fs.readFileSync(CLAVES, 'utf8')) : {});
const hmac = (clave, texto) => crypto.createHmac('sha256', clave).update(texto, 'utf8').digest('hex');
const esperar = (ms) => new Promise((ok) => setTimeout(ok, ms));

// Abre una conexion y espera el saludo del conector.
function saludar(puerto) {
  return new Promise((ok, mal) => {
    const s = net.connect(puerto, '127.0.0.1');
    let texto = '';
    const fallo = () => { s.destroy(); mal(new Error('el conector no responde')); };
    s.setEncoding('utf8').setTimeout(8000, fallo);
    s.on('error', fallo).on('close', fallo);
    s.on('data', function leer(d) {
      texto += d;
      const m = texto.match(/^SOPORTE1 (\w+)\n/);
      if (!m) return;
      s.removeListener('data', leer);
      s.removeAllListeners('close').removeAllListeners('timeout');
      ok({ s, nonce: m[1] });
    });
  });
}

function enviar({ s, nonce }, clave, comando) {
  return new Promise((ok, mal) => {
    let texto = '';
    s.setTimeout(620000, () => s.destroy(new Error('tiempo agotado')));
    s.on('data', (d) => { texto += d; if (texto.length > 3e6) s.destroy(new Error('respuesta demasiado grande')); });
    s.on('error', mal);
    s.on('close', () => {
      // Tres partes: estado, salida en base64 (puede ir vacia) y firma.
      const partes = texto.replace(/\n$/, '').split(' ');
      if (partes.length !== 3 || partes[2] !== hmac(clave, `${nonce} r ${partes[0]} ${partes[1]}`)) {
        return mal(new Error('el equipo rechazó la orden o la respuesta no está firmada'));
      }
      ok({ ok: partes[0] === '1', salida: Buffer.from(partes[1], 'base64').toString('utf8') });
    });
    const b64 = Buffer.from(comando, 'utf8').toString('base64');
    s.write(`${b64} ${hmac(clave, `${nonce} ${b64}`)}\n`);
  });
}

// Deja el tunel guardado en la configuracion del equipo y devuelve el puerto local.
function configurarTunel(id, usados) {
  const archivo = path.join(PEERS, `${id}.toml`);
  if (!fs.existsSync(archivo)) {
    fs.mkdirSync(PEERS, { recursive: true });
    fs.writeFileSync(archivo, 'port_forwards = []\n');
  }
  const texto = fs.readFileSync(archivo, 'utf8');
  const actual = texto.match(new RegExp(`(\\d+),\\s*["']localhost["'],\\s*${REMOTO}\\b`));
  if (actual) return Number(actual[1]);
  let puerto = 18771;
  while (usados.includes(puerto)) puerto++;
  const entrada = `[${puerto}, "localhost", ${REMOTO}]`;
  if (!/^port_forwards = \[/m.test(texto)) throw new Error('No se encontró la sección de túneles del equipo');
  fs.copyFileSync(archivo, `${archivo}.bak`);
  fs.writeFileSync(archivo, texto.replace(/^port_forwards = \[(\])?/m,
    (_, vacio) => (vacio ? `port_forwards = [${entrada}]` : `port_forwards = [${entrada}, `)));
  return puerto;
}

module.exports = function iniciar({ db, guardar, anotar, chat }) {
  const vistos = new Map();
  const tareas = new Map();
  const colas = new Map();

  async function conectar(e, password) {
    e.puerto = configurarTunel(e.id, Object.values(db.equipos).filter((x) => x !== e).map((x) => x.puerto));
    guardar();
    try { return await saludar(e.puerto); } catch { /* tunel cerrado: abrirlo */ }
    spawn(RUSTDESK, ['--port-forward', e.id, '--password', password], { detached: true, stdio: 'ignore' }).unref();
    for (let i = 0; i < 12; i++) {
      await esperar(2500);
      try { return await saludar(e.puerto); } catch { /* reintentar */ }
    }
    throw new Error('Sin respuesta: revisa que el equipo esté encendido y tenga el conector instalado');
  }

  async function correr(e, comando, tarea) {
    try {
      const datos = claves()[e.id];
      if (!datos) throw new Error('Falta registrar el equipo con su código SOPORTE1');
      const conexion = await conectar(e, datos.password);
      vistos.set(e.id, Date.now());
      Object.assign(tarea, await enviar(conexion, datos.clave, comando));
      e.conector = true;
    } catch (err) {
      Object.assign(tarea, { ok: false, salida: `ERROR: ${err.message}` });
    }
    chat.agregar(e.id, { autor: 'Sistema', texto: `PS> ${comando}\n${tarea.salida.slice(0, 4000)}` });
    anotar(e, `Comando ${tarea.ok ? 'terminado' : 'con error'}`, `PS> ${comando}\n${tarea.salida.slice(0, 4000)}`);
    guardar();
  }

  // Los comandos de un mismo equipo se ejecutan en orden.
  function ejecutar(e, comando) {
    const id = crypto.randomUUID();
    const tarea = {};
    tareas.set(id, tarea);
    colas.set(e.id, (colas.get(e.id) || Promise.resolve())
      .then(() => correr(e, comando, tarea)).catch((err) => console.error(err.message)));
    return id;
  }

  // Registra un equipo con el codigo que muestra el conector.
  function agregar(codigo) {
    const m = String(codigo).match(/SOPORTE1:([A-Za-z0-9+/=]+)/);
    if (!m) throw new Error('Código no válido');
    const d = JSON.parse(Buffer.from(m[1], 'base64').toString('utf8'));
    if (!/^\d{6,12}$/.test(d.id) || !d.clave || !d.password) throw new Error('Código incompleto');
    const todas = claves();
    todas[d.id] = { clave: String(d.clave), password: String(d.password) };
    fs.writeFileSync(CLAVES, JSON.stringify(todas, null, 2));
    const e = db.equipos[d.id] || (db.equipos[d.id] = {
      id: d.id, nombre: String(d.equipo).slice(0, 60), departamento: '', notas: '', historial: [],
    });
    Object.assign(e, { usuario: String(d.usuario).slice(0, 80), sistema: String(d.sistema).slice(0, 60), conector: true });
    anotar(e, 'Equipo registrado con el código del conector');
    guardar();
    return e;
  }

  return {
    ejecutar, agregar,
    tarea: (id) => tareas.get(id),
    enLinea: (id) => Date.now() - (vistos.get(id) || 0) < 120000,
  };
};
Object.assign(module.exports, { saludar, enviar });
