// Interfaz del chat. Se crea una vez por equipo para no perder lo que se esta escribiendo.
let chatActual = null;

function abrirChat(e) {
  if (chatActual?.id === e.id) return chatActual.caja;
  const lista = crear('div', { className: 'mensajes' });
  const aviso = crear('div', { className: 'suave' });
  const texto = crear('textarea', { rows: 3, placeholder: 'Mensaje (Enter envía, Shift+Enter salta línea)' });
  const archivo = crear('input', { type: 'file', hidden: true });

  async function publicar(datos) {
    const r = await fetch('/api/chat', {
      method: 'POST', headers: { 'X-Panel': '1' },
      body: JSON.stringify({ id: e.id, autor: 'Técnico', ...datos }),
    });
    if (!r.ok) return alert('No se pudo enviar (máximo 10 MB por archivo)');
    await refrescarChat();
  }
  const enviarTexto = async () => {
    const t = texto.value.trim();
    if (!t) return;
    texto.value = '';
    await publicar({ texto: t });
  };
  texto.onkeydown = (ev) => {
    if (ev.key === 'Enter' && !ev.shiftKey) { ev.preventDefault(); enviarTexto(); }
  };

  const aBase64 = (blob) => new Promise((ok) => {
    const lector = new FileReader();
    lector.onload = () => ok(lector.result.split(',')[1]);
    lector.readAsDataURL(blob);
  });
  const enviarArchivo = async (blob, nombre) => {
    if (blob.size > 10e6) return alert('Máximo 10 MB');
    await publicar({ adjunto: { nombre, datos: await aBase64(blob) } });
  };
  archivo.onchange = async () => {
    if (archivo.files[0]) await enviarArchivo(archivo.files[0], archivo.files[0].name);
    archivo.value = '';
  };
  texto.onpaste = (ev) => {
    const f = ev.clipboardData.files[0];
    if (f) { ev.preventDefault(); enviarArchivo(f, f.name); }
  };

  // Nota de voz: graba audio y lo envia como adjunto.
  let grabadora = null;
  const voz = crear('button', { type: 'button', title: 'Nota de voz', textContent: '🎤 Nota' });
  voz.onclick = async () => {
    if (grabadora) return grabadora.stop();
    try {
      const flujo = await navigator.mediaDevices.getUserMedia({ audio: true });
      const trozos = [];
      grabadora = new MediaRecorder(flujo);
      grabadora.ondataavailable = (ev) => trozos.push(ev.data);
      grabadora.onstop = () => {
        flujo.getTracks().forEach((t) => t.stop());
        grabadora = null;
        voz.textContent = '🎤 Nota';
        enviarArchivo(new Blob(trozos, { type: 'audio/webm' }), 'nota-de-voz.webm');
      };
      grabadora.start();
      voz.textContent = '⏹ Detener';
    } catch { alert('No se pudo usar el micrófono'); }
  };

  // Dictado: convierte la voz en texto usando el servicio del navegador.
  const Reconocer = window.SpeechRecognition || window.webkitSpeechRecognition;
  const dictar = crear('button', { type: 'button', textContent: '🗣 Dictar', disabled: !Reconocer });
  dictar.onclick = () => {
    const r = new Reconocer();
    r.lang = 'es-ES';
    r.onresult = (ev) => { texto.value = `${texto.value} ${ev.results[0][0].transcript}`.trim(); };
    r.onend = () => { dictar.textContent = '🗣 Dictar'; };
    r.onerror = (ev) => alert(`Dictado no disponible: ${ev.error}`);
    r.start();
    dictar.textContent = '… escuchando';
  };

  const caja = crear('div', { className: 'chat' }, lista, aviso, texto,
    crear('div', { className: 'fila' },
      crear('button', { type: 'button', title: 'Adjuntar archivo', textContent: '📎', onclick: () => archivo.click() }),
      voz, dictar,
      crear('button', { type: 'button', className: 'primario', textContent: 'Enviar', onclick: enviarTexto })),
    archivo);
  chatActual = { id: e.id, caja, lista, aviso, total: -1 };
  refrescarChat();
  return caja;
}

function burbuja(id, m) {
  const clase = m.autor === 'Agente' ? 'agente' : m.autor === 'Sistema' ? 'sistema' : 'mio';
  const el = crear('div', { className: `burbuja ${clase}` },
    crear('small', {}, `${m.autor} · ${new Date(m.fecha).toLocaleString('es')}`));
  if (m.texto) el.append(crear('div', { textContent: m.texto }));
  if (m.adjunto) {
    const url = `/adjunto?id=${encodeURIComponent(id)}&f=${encodeURIComponent(m.adjunto.archivo)}`;
    if (m.adjunto.tipo.startsWith('audio/')) el.append(crear('audio', { controls: true, src: url }));
    else if (m.adjunto.tipo.startsWith('image/')) el.append(crear('img', { src: url, alt: m.adjunto.nombre }));
    else el.append(crear('a', { href: url, textContent: `📄 ${m.adjunto.nombre}`, download: m.adjunto.nombre }));
  }
  return el;
}

async function refrescarChat() {
  const c = chatActual;
  if (!c) return;
  const r = await (await fetch(`/api/chat?id=${encodeURIComponent(c.id)}`)).json();
  c.aviso.textContent = r.escribiendo ? 'El agente está escribiendo…' : '';
  if (r.mensajes.length === c.total) return;
  c.total = r.mensajes.length;
  c.lista.replaceChildren(...r.mensajes.map((m) => burbuja(c.id, m)));
  c.lista.scrollTop = c.lista.scrollHeight;
}

setInterval(refrescarChat, 2000);
