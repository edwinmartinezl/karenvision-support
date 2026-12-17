// Panel de administracion (prototipo). Solo accesible desde este PC.
// Uso: node servidor.js  ->  http://127.0.0.1:8770
const http = require('http');
const fs = require('fs');
const path = require('path');
const { spawn } = require('child_process');
const chat = require('./chat');
const bitacora = require('./bitacora');
const pin = require('./pin');
const iniciarConectores = require('./tunel');

const PORT = 8770;
const DATA = path.join(__dirname, 'data');
const ARCHIVO = path.join(DATA, 'panel.json');
const PEERS = path.join(process.env.APPDATA || '', 'RustDesk', 'config', 'peers');
const RUSTDESK = path.join(process.env.ProgramFiles || '', 'RustDesk', 'rustdesk.exe');
fs.mkdirSync(DATA, { recursive: true });

let db = { departamentos: ['Gerencia', 'IT', 'Administracion', 'Ventas'], equipos: {} };
if (fs.existsSync(ARCHIVO)) db = JSON.parse(fs.readFileSync(ARCHIVO, 'utf8'));
const guardar = () => fs.writeFileSync(ARCHIVO, JSON.stringify(db, null, 2));

// Cada anotacion queda en el panel y en la bitacora del equipo.
function anotar(equipo, texto, detalle) {
  equipo.historial.unshift({ fecha: new Date().toISOString(), texto });
  bitacora.registrar(equipo, texto, detalle);
}

// Lee SOLO nombre, usuario, sistema y alias. Las contrasenas del archivo se ignoran.
function importar() {
  if (!fs.existsSync(PEERS)) return 0;
  let nuevos = 0;
  for (const archivo of fs.readdirSync(PEERS).filter((f) => f.endsWith('.toml'))) {
    const id = archivo.slice(0, -5);
    if (!/^\w[\w.-]*$/.test(id) || db.equipos[id]) continue;
    const info = {};
    for (const linea of fs.readFileSync(path.join(PEERS, archivo), 'utf8').split(/\r?\n/)) {
      const m = linea.match(/^(hostname|username|platform|alias)\s*=\s*['"](.*)['"]\s*$/);
      if (m) info[m[1]] = m[2];
    }
    db.equipos[id] = {
      id, nombre: info.alias || info.hostname || id, usuario: info.username || '',
      sistema: info.platform || '', departamento: '', notas: '', historial: [],
    };
    anotar(db.equipos[id], 'Importado desde RustDesk');
    nuevos++;
  }
  guardar();
  return nuevos;
}

function responder(res, codigo, obj) {
  res.writeHead(codigo, { 'Content-Type': 'application/json; charset=utf-8' });
  res.end(JSON.stringify(obj));
}

function cuerpo(req) {
  return new Promise((ok, mal) => {
    let texto = '';
    req.setEncoding('utf8');
    req.on('data', (d) => { texto += d; if (texto.length > 15e6) req.destroy(); });
    req.on('end', () => { try { ok(JSON.parse(texto || '{}')); } catch (e) { mal(e); } });
    req.on('error', mal);
  });
}

importar();
Object.values(db.equipos).filter((e) => e.conector).forEach(bitacora.asegurar);
const conectores = iniciarConectores({ db, guardar, anotar, chat });

http.createServer(async (req, res) => {
  try {
    // Evita que otras paginas web usen el panel a traves del navegador.
    if (![`127.0.0.1:${PORT}`, `localhost:${PORT}`].includes(req.headers.host)) return responder(res, 403, {});
    if (req.method === 'POST' && req.headers['x-panel'] !== '1') return responder(res, 403, {});

    if (req.url === '/') {
      res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
      return res.end(fs.readFileSync(path.join(__dirname, 'index.html')));
    }
    const url = new URL(req.url, 'http://x');
    const conocido = (id) => (Object.hasOwn(db.equipos, id) ? db.equipos[id] : null);
    if (req.url === '/chat-ui.js') {
      res.writeHead(200, { 'Content-Type': 'text/javascript; charset=utf-8' });
      return res.end(fs.readFileSync(path.join(__dirname, 'chat-ui.js')));
    }
    if (req.url === '/api/datos') {
      const equipos = Object.fromEntries(Object.entries(db.equipos)
        .map(([id, eq]) => [id, { ...eq, enLinea: conectores.enLinea(id) }]));
      return responder(res, 200, { ...db, equipos });
    }
    if (req.method === 'GET' && url.pathname === '/api/tarea') {
      return responder(res, 200, conectores.tarea(url.searchParams.get('id')) || {});
    }
    if (req.method === 'GET' && url.pathname === '/api/chat') {
      const eq = conocido(url.searchParams.get('id'));
      if (!eq) return responder(res, 404, {});
      return responder(res, 200, { mensajes: chat.leer(eq.id), escribiendo: chat.ocupados.has(eq.id) });
    }
    if (req.method === 'GET' && url.pathname === '/adjunto') {
      const eq = conocido(url.searchParams.get('id'));
      if (!eq) return responder(res, 404, {});
      return chat.enviarAdjunto(res, eq.id, url.searchParams.get('f') || '');
    }
    if (req.method !== 'POST') return responder(res, 404, {});

    const b = await cuerpo(req);
    if (req.url === '/api/importar') return responder(res, 200, { nuevos: importar() });

    if (req.url === '/api/departamento') {
      const nombre = String(b.nombre || '').trim().slice(0, 40);
      if (nombre && !db.departamentos.includes(nombre)) db.departamentos.push(nombre);
      guardar();
      return responder(res, 200, {});
    }

    if (req.url === '/api/agregar') {
      const nuevo = conectores.agregar(b.codigo);
      return responder(res, 200, { id: nuevo.id, nombre: nuevo.nombre });
    }

    if (req.url === '/api/pin') {
      pin.definir(b.nuevo, b.actual);
      return responder(res, 200, {});
    }

    const e = Object.hasOwn(db.equipos, b.id) ? db.equipos[b.id] : null;
    if (!e) return responder(res, 404, { error: 'equipo desconocido' });

    // En los equipos criticos, enviar ordenes o ver la pantalla exige el PIN.
    if (e.critico && (req.url === '/api/ejecutar' || req.url === '/api/conectar')) pin.exigir(b.pin);

    if (req.url === '/api/chat') {
      const texto = String(b.texto || '').slice(0, 8000);
      const adjunto = b.adjunto ? chat.guardarAdjunto(e.id, b.adjunto) : undefined;
      if (!texto && !adjunto) return responder(res, 400, { error: 'mensaje vacio' });
      chat.agregar(e.id, { autor: b.autor === 'Claude Code' ? 'Claude Code' : 'Técnico', texto, adjunto });
      if (texto) chat.responderAgente(e);
      return responder(res, 200, {});
    }
    if (req.url === '/api/ejecutar') {
      const comando = String(b.comando || '').slice(0, 20000);
      if (!comando) return responder(res, 400, { error: 'comando vacío' });
      return responder(res, 200, { tarea: conectores.ejecutar(e, comando) });
    }
    if (req.url === '/api/equipo') {
      if (b.critico !== undefined && !!b.critico !== !!e.critico) {
        if (!b.critico) pin.exigir(b.pin); // quitar la proteccion tambien lo pide
        e.critico = !!b.critico;
        anotar(e, e.critico ? 'Marcado como equipo crítico (requiere PIN)' : 'Ya no es equipo crítico');
      }
      const nombre = String(b.nombre || '').trim().slice(0, 60);
      if (nombre && nombre !== e.nombre) {
        const antes = e.nombre;
        bitacora.renombrar(e, nombre);
        anotar(e, `Nombre: ${antes} -> ${nombre}`);
      }
      if (b.motor !== undefined && b.motor !== (e.motor || '')) {
        e.motor = chat.MOTORES.includes(b.motor) ? b.motor : '';
        anotar(e, `Motor del agente: ${e.motor || 'sin agente'}`);
      }
      if (b.departamento !== undefined && b.departamento !== e.departamento) {
        e.departamento = String(b.departamento);
        anotar(e, `Departamento: ${e.departamento || 'sin asignar'}`);
      }
      if (b.nota) anotar(e, `Nota: ${String(b.nota).slice(0, 1000)}`);
    } else if (req.url === '/api/conectar') {
      if (!fs.existsSync(RUSTDESK)) return responder(res, 500, { error: 'RustDesk no encontrado' });
      spawn(RUSTDESK, ['--connect', e.id], { detached: true, stdio: 'ignore' }).unref();
      anotar(e, 'Conexion abierta desde el panel');
    } else {
      return responder(res, 404, {});
    }
    guardar();
    responder(res, 200, {});
  } catch (err) {
    responder(res, 400, { error: err.message });
  }
}).listen(PORT, '127.0.0.1', () => console.log(`Panel en http://127.0.0.1:${PORT}`));
