// Bitacora por equipo en archivos Markdown (se pueden abrir como boveda de Obsidian).
const fs = require('fs');
const path = require('path');

const CARPETA = path.join(__dirname, '..', 'bitacora');

const archivo = (e) => path.join(CARPETA, `${String(e.nombre).replace(/[^\w-]/g, '_')}-${e.id}.md`);

function linea(fecha, texto, detalle) {
  const cuando = new Date(fecha).toLocaleString('sv-SE').slice(0, 16);
  const bloque = detalle ? `\n\n~~~~text\n${String(detalle).trimEnd()}\n~~~~\n` : '';
  return `\n- **${cuando}** ${String(texto).replace(/\s*\n\s*/g, ' ')}${bloque}`;
}

// Crea la bitacora con la ficha y el historial que ya existia.
function crear(e) {
  fs.mkdirSync(CARPETA, { recursive: true });
  const ficha = `---\nid: "${e.id}"\nequipo: ${JSON.stringify(e.nombre)}\nsistema: ${JSON.stringify(e.sistema || '')}\n`
    + `usuario: ${JSON.stringify(e.usuario || '')}\n---\n\n# ${e.nombre}\n\n## Registro\n`;
  const previo = [...e.historial].reverse().map((h) => linea(h.fecha, h.texto)).join('');
  fs.writeFileSync(archivo(e), ficha + previo);
}

module.exports = {
  asegurar(e) { if (!fs.existsSync(archivo(e))) crear(e); },
  // Se llama despues de agregar la anotacion a e.historial.
  registrar(e, texto, detalle) {
    if (!fs.existsSync(archivo(e))) {
      // Importar un equipo de RustDesk no basta para abrirle bitacora.
      if (!e.conector) return;
      return crear(e);
    }
    fs.appendFileSync(archivo(e), linea(Date.now(), texto, detalle));
  },
  // Cambia el nombre del equipo y conserva su bitacora.
  renombrar(e, nombre) {
    const viejo = archivo(e);
    e.nombre = nombre;
    if (fs.existsSync(viejo) && viejo !== archivo(e)) fs.renameSync(viejo, archivo(e));
  },
  leer(e, maximo) {
    return fs.existsSync(archivo(e)) ? fs.readFileSync(archivo(e), 'utf8').slice(-maximo) : '(sin registros)';
  },
};
