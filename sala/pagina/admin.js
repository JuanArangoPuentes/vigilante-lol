// El panel del administrador: las cuentas, las salas y los avisos. Aqui solo se pide; quien decide si se puede es el servidor.
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
const NOPUEDE = 'El servidor no puede atender ahora mismo. Prueba más tarde.';
export async function api(yo, que, d = {}) {
  const sitio = yo.servidor.replace(/^ws/, 'http'); let r;
  try { r = await fetch(sitio + '/api/' + que, { method: 'POST', body: JSON.stringify({ sesion: yo.sesion, ...d }), signal: AbortSignal.timeout(15_000) }); }
  // Con el cupo del dia gastado o un fallo suyo contesta Cloudflare con una pagina de error, que el navegador no deja leer desde aqui
  // y parece que no haya conexion. Sin intentar leerla, si que dice si hay alguien al otro lado.
  catch { return { mal: await fetch(sitio + '/cambiar', { mode: 'no-cors', cache: 'no-store', signal: AbortSignal.timeout(6000) }).then(() => NOPUEDE, () => 'No hay conexión con el servidor.') }; }
  return r.json().catch(() => ({ mal: NOPUEDE }));
}
const HACE = new Intl.RelativeTimeFormat('es', { numeric: 'auto' });
const hace = t => { const s = (t - Date.now()) / 1000; return s > -90 ? 'ahora' : s > -5400 ? HACE.format(Math.round(s / 60), 'minute') : s > -129_600 ? HACE.format(Math.round(s / 3600), 'hour') : HACE.format(Math.round(s / 86_400), 'day'); };

const lisa = t => t.normalize('NFKD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

export async function panel(yo, raiz, avisa) {
  let datos = null, enlaces = new Map(), seguro = null, busca = '';
  const cabecera = crea('header', 'cabecera'), resumen = crea('p'), cuerpo = crea('div', 'cuerpo'); cabecera.append(crea('h1', '', 'Administración'), resumen); raiz.replaceChildren(cabecera, cuerpo);
  resumen.textContent = 'Pidiendo los datos al servidor…';
  /** El «¿Seguro?» dura ocho segundos: olvidado, un solo clic horas despues borraria una cuenta, y mientras el panel no se pone al dia. */
  const olvida = () => { if (!seguro) return; clearTimeout(seguro.caduca); seguro.b.textContent = seguro.texto; seguro.b.classList.remove('seguro'); seguro = null; };
  /** Un boton. Los que no tienen vuelta atras piden pulsar otra vez. @param clave de quien es: al repintar, el teclado se queda en el mismo */
  const mando = (texto, f, { peligro, clase = '', clave } = {}) => {
    const b = crea('button', [clase, peligro && 'peligro'].filter(Boolean).join(' '), texto); b.type = 'button'; if (clave) b.dataset.clave = clave;
    b.onclick = async () => {
      const ya = seguro?.b === b; olvida();
      if (peligro && !ya) { b.textContent = '¿Seguro? Pulsa otra vez'; b.classList.add('seguro'); seguro = { b, texto, caduca: setTimeout(olvida, 8000) }; return; }
      b.disabled = true; try { await f(b); } finally { b.disabled = false; }
    };
    return b;
  };
  const hace_ = (que, d, bien) => async () => { const r = await api(yo, 'admin/' + que, d); if (r.mal) avisa(r.mal, true); else { avisa(''); bien?.(r); } await trae(); };
  const copia = t => async b => { try { await navigator.clipboard.writeText(t); b.textContent = 'Copiado'; setTimeout(() => { b.textContent = 'Copiar'; }, 2000); } catch { avisa('No se pudo copiar. Selecciónalo a mano.', true); } };
  const tabla = (cabeza, filas) => { const d = crea('div', 'ancha'), t = crea('table'), h = crea('tr'); d.dataset.ancha = 1; h.append(...cabeza.map(c => crea('th', '', c))); t.append(h, ...filas.map(f => { const r = crea('tr'); r.append(...f.map(c => { const d = crea('td'); d.append(...[c].flat()); return d; })); return r; })); d.append(t); return d; };
  const titular = (texto, ...l) => { const d = crea('div', 'titular'); d.append(crea('h2', '', texto), ...l); return d; };
  const quien = (c, dentro) => [crea('b', '', c?.nombre ?? 'Cuenta eliminada'), ' ', crea('span', 'nota', c?.codigo ?? ''), ...(dentro ? [' ', crea('span', 'estado activa', 'Dentro ahora')] : [])];
  /** Las cuentas, primero las que estan activas y luego por la ultima vez que se han visto. Se ordenan una vez y no se mueven del sitio: si cambiaran mientras se mira, un clic podria caer en otra. */
  const puesto = new Map(), ordena = l => {
    for (const c of l.filter(c => !puesto.has(c.id)).sort((a, b) => !!b.admin - !!a.admin || !!a.bloqueada - !!b.bloqueada || !!b.activa - !!a.activa || (b.vista ?? 0) - (a.vista ?? 0))) puesto.set(c.id, puesto.size);
    return [...l].sort((a, b) => puesto.get(a.id) - puesto.get(b.id));
  };
  const enlace = (cuenta, clase) => mando('Cambiar contraseña', hace_('enlace', { cuenta }, r => enlaces.set(cuenta, { nombre: r.nombre, url: yo.servidor.replace(/^ws/, 'http') + '/cambiar#' + r.enlace })), { clase, clave: 'enlace ' + cuenta });

  function olvidadas({ avisos }, de, jefe) {
    const s = crea('section', 'avisos'); s.append(crea('h2', '', avisos.length ? 'Contraseñas olvidadas' : 'Cambiar una contraseña'));
    for (const a of avisos) { const d = crea('div', 'tarjeta linea'); d.append(crea('span', '', `${de(a.cuenta)?.nombre} (${de(a.cuenta)?.codigo}) quiere cambiar su contraseña, ${hace(a.cuando)}.`), enlace(a.cuenta, 'principal'), mando('Descartar', hace_('descartar', { cuenta: a.cuenta }))); s.append(d); }
    for (const [id, l] of enlaces) {
      const d = crea('div', 'tarjeta'), i = crea('input'), f = crea('div', 'linea'); i.value = l.url; i.readOnly = true; i.onfocus = () => i.select(); i.setAttribute('aria-label', 'Enlace');
      f.append(i, mando('Copiar', copia(l.url)), mando('Quitar', async () => { enlaces.delete(id); pinta(); }));
      d.append(crea('p', '', `Enlace para ${l.nombre}. ${id === jefe ? 'Se abre y se escribe la contraseña nueva' : 'Hay que enviárselo a esa persona'}; vale un día y una sola vez.`), f); s.append(d);
    }
    return s;
  }
  function deSalas({ salas }, de) {
    const s = crea('section'), f = crea('form', 'linea'), n = crea('input'), b = crea('button', salas.length ? '' : 'principal', 'Crear sala');
    n.placeholder = 'Nombre de la sala'; n.maxLength = 40; n.required = true; n.setAttribute('aria-label', 'Nombre de la sala'); f.append(n, b); f.onsubmit = e => { e.preventDefault(); hace_('crearsala', { nombre: n.value })(); };
    s.append(titular('Salas de voz', f), ...salas.map(q => {
      const d = crea('div', 'sala'), l = crea('div', 'linea'), m = crea('span', 'mandos'), cod = q.codigo.slice(0, 4) + '-' + q.codigo.slice(4);
      l.append(crea('b', '', q.nombre), ...(q.dentro ? [crea('span', 'estado activa', q.dentro + (q.dentro === 1 ? ' persona dentro' : ' personas dentro'))] : []), crea('span', 'nota', 'Código para entrar:'), crea('span', 'codigo', cod), m);
      m.append(mando('Copiar', copia(cod)), mando('Cambiar código', hace_('codigosala', { sala: q.id })), mando('Borrar sala', hace_('borrarsala', { sala: q.id }), { peligro: true }));
      d.append(l, q.miembros.length ? tabla(['Persona', 'Desde', ''], q.miembros.map(m => {
        const c = de(m.cuenta), k = (cambio, que) => [hace_('miembro', { sala: q.id, cuenta: m.cuenta, cambio }), { clave: [que, q.id, m.cuenta].join(' ') }];
        return [quien(c, m.dentro), hace(m.desde), c?.admin ? crea('span', 'estado', 'Administrador') : m.fuera ? [crea('span', 'estado bloqueada', 'Fuera de la sala'), mando('Readmitir', ...k({ fuera: false }, 'fuera'))]
          : [mando(m.mudo ? 'Dejar que hable' : 'Silenciar', ...k({ mudo: !m.mudo }, 'mudo')), mando(m.sinchat ? 'Dejar que escriba' : 'Prohibir escribir', ...k({ sinchat: !m.sinchat }, 'sinchat')), mando('Sacar', ...k({ fuera: true }, 'fuera'))]];
      })) : crea('p', 'nota', 'Nadie ha puesto todavía el código.')); return d;
    }));
    if (!salas.length) s.append(crea('p', 'nota', 'Todavía no hay ninguna. Al crear una sale su código, que hay que enviar a cada persona para que pueda entrar.'));
    return s;
  }
  function deCuentas({ cuentas }, activas) {
    const s = crea('section'), n = crea('input'), l = ordena(cuentas), t = tabla(['Usuario', 'Estado', 'Creada', 'Versión', ''], l.map(c => [quien(c),
      c.bloqueada ? crea('span', 'estado bloqueada', 'Bloqueada') : c.activa ? crea('span', 'estado activa', c.en ? 'En ' + c.en : 'Activa ahora') : crea('span', 'estado', c.vista ? 'Vista ' + hace(c.vista) : 'Sin usar todavía'), new Date(c.creada).toLocaleDateString('es'), c.version || '',
      c.admin ? [enlace(c.id)] : [enlace(c.id), mando(c.bloqueada ? 'Desbloquear' : 'Bloquear', hace_('bloquear', { cuenta: c.id, si: !c.bloqueada }), { clave: 'bloquear ' + c.id }), mando('Eliminar', hace_('eliminar', { cuenta: c.id }), { peligro: true, clave: 'eliminar ' + c.id })]]));
    const filas = [...t.querySelectorAll('tr')].slice(1), nada = crea('p', 'nota pie', 'Ninguna cuenta con ese nombre o ese código.');
    const filtra = () => { const q = lisa(busca.trim()); let van = 0; filas.forEach((f, i) => { f.hidden = !lisa(l[i].nombre + ' ' + l[i].codigo).includes(q); if (!f.hidden) van++; }); nada.hidden = van > 0; };
    n.placeholder = 'Buscar una cuenta'; n.setAttribute('aria-label', 'Buscar una cuenta'); n.value = busca; n.oninput = () => { busca = n.value; filtra(); }; filtra();
    s.append(titular(`Cuentas: ${cuentas.length}, ${activas} ${activas === 1 ? 'activa' : 'activas'} ahora`, ...(cuentas.length > 8 || busca ? [n] : [])), t, nada, crea('p', 'nota pie', descargas));
    return s;
  }
  function pinta() {
    olvida(); const estaba = raiz.contains(document.activeElement) && document.activeElement.dataset.clave;
    const de = id => datos.cuentas.find(c => c.id === id), activas = datos.cuentas.filter(c => c.activa).length, cuantas = (n, una, varias) => `${n} ${n === 1 ? una : varias}`;
    resumen.textContent = [cuantas(datos.cuentas.length, 'cuenta', 'cuentas'), cuantas(datos.salas.length, 'sala', 'salas'), cuantas(activas, 'persona usando el programa ahora', 'personas usando el programa ahora')].join(' · ');
    cuerpo.replaceChildren(...(datos.avisos.length || enlaces.size ? [olvidadas(datos, de, datos.cuentas.find(c => c.admin)?.id)] : []), deSalas(datos, de), deCuentas(datos, activas));
    if (estaba) [...raiz.querySelectorAll('[data-clave]')].find(b => b.dataset.clave === estaba)?.focus({ preventScroll: true });
  }

  let descargas = '', quieta = false, movido = -1e9, traido = 0;
  /** @param sola se pone al dia por su cuenta: si justo ahora se esta usando el raton, se deja para luego, que lo de abajo se podria correr de sitio */
  async function trae(sola) {
    traido = performance.now(); const d = await api(yo, 'admin/panel');
    if (d.mal) { if (!datos) resumen.textContent = 'Todavía sin datos. Se vuelve a pedir cada 20 segundos.'; return avisa(d.mal, true); }
    if (sola && (performance.now() - movido < 1500 || quieta || seguro)) { traido -= 15_000; return; }
    if (sola && !datos) avisa(''); datos = d; pinta();
  }
  // Quien lo ha descargado sin crear cuenta no se puede saber; cuantas veces, si: lo cuenta la pagina de donde se baja.
  fetch('https://api.github.com/repos/JuanArangoPuentes/vigilante-lol/releases?per_page=100').then(r => r.json()).then(l => { const n = l.flatMap(r => r.assets).reduce((a, x) => a + x.download_count, 0); descargas = `El instalador se ha descargado ${n.toLocaleString('es')} veces, contando las actualizaciones.`; if (datos) pinta(); }).catch(() => {});
  raiz.addEventListener('focusin', e => { quieta = e.target.tagName === 'INPUT'; }); raiz.addEventListener('focusout', () => { quieta = false; });
  for (const x of ['pointermove', 'pointerdown', 'keydown', 'wheel']) raiz.addEventListener(x, () => { movido = performance.now(); }, { passive: true });
  await trae(); setInterval(() => { if (performance.now() - traido > 20_000 && !document.hidden && !quieta && !seguro && document.body.className === 'admin') trae(true); }, 1000);
}
