// PIN de 4 digitos para los equipos criticos. Se guarda solo como huella (scrypt), nunca el numero.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const ARCHIVO = path.join(__dirname, 'data', 'pin.json');
let fallos = 0;
let bloqueadoHasta = 0;

const huella = (pin, sal) => crypto.scryptSync(String(pin), sal, 32);
const definido = () => fs.existsSync(ARCHIVO);

// Lanza un error si el PIN no es correcto. Tras 5 fallos se bloquea 15 minutos.
function exigir(pin) {
  if (!definido()) throw new Error('Falta definir el PIN: ejecuta .\\soporte.ps1 pin');
  if (Date.now() < bloqueadoHasta) throw new Error('Demasiados intentos fallidos. Espera 15 minutos.');
  const { sal, hash } = JSON.parse(fs.readFileSync(ARCHIVO, 'utf8'));
  if (!pin) throw new Error('Este equipo es crítico: se necesita el PIN');
  if (!crypto.timingSafeEqual(huella(pin, sal), Buffer.from(hash, 'hex'))) {
    if (++fallos >= 5) { bloqueadoHasta = Date.now() + 15 * 60000; fallos = 0; }
    throw new Error('PIN incorrecto');
  }
  fallos = 0;
}

// Crear o cambiar el PIN. Para cambiarlo hay que dar el actual.
function definir(nuevo, actual) {
  if (!/^\d{4}$/.test(String(nuevo))) throw new Error('El PIN debe tener 4 dígitos');
  if (definido()) exigir(actual);
  const sal = crypto.randomBytes(16).toString('hex');
  fs.writeFileSync(ARCHIVO, JSON.stringify({ sal, hash: huella(nuevo, sal).toString('hex') }));
}

module.exports = { definido, exigir, definir };
