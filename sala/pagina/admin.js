// El panel del administrador: las cuentas, las salas y los avisos. Aqui solo se pide; quien decide si se puede es el servidor.
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
export const api = (yo, que, d = {}) => fetch(yo.servidor.replace(/^ws/, 'http') + '/api/' + que, { method: 'POST', body: JSON.stringify({ sesion: yo.sesion, ...d }), signal: AbortSignal.timeout(15_000) }).then(r => r.json()).catch(() => ({ mal: 'No hay conexión con el servidor.' }));
const HACE = new Intl.RelativeTimeFormat('es', { numeric: 'auto' });
const hace = t => { const s = (t - Date.now()) / 1000; return s > -90 ? 'ahora' : s > -5400 ? HACE.format(Math.round(s / 60), 'minute') : s > -129_600 ? HACE.format(Math.round(s / 3600), 'hour') : HACE.format(Math.round(s / 86_400), 'day'); };

export async function panel(yo, raiz, avisa) {
  let datos = null, enlaces = new Map(), seguro = '';
  /** Un boton. Los que no tienen vuelta atras piden pulsar otra vez. */
  const mando = (texto, f, { peligro, clase = 'suave' } = {}) => {
    const b = crea('button', clase, seguro === peligro && peligro ? '¿Seguro? Pulsa otra vez' : texto); b.type = 'button';
    b.onclick = async () => { if (peligro && seguro !== peligro) { seguro = peligro; return pinta(); } seguro = ''; b.disabled = true; await f(); };
    return b;
  };
  const hace_ = (que, d, bien) => async () => { const r = await api(yo, 'admin/' + que, d); if (r.mal) avisa(r.mal, true); else { avisa(''); bien?.(r); } await trae(); };
  const copia = async t => { try { await navigator.clipboard.writeText(t); avisa('Copiado.'); } catch { avisa('No se pudo copiar. Selecciónalo a mano.', true); } };
  const tabla = (cabeza, filas) => { const t = crea('table'), h = crea('tr'); h.append(...cabeza.map(c => crea('th', '', c))); t.append(h, ...filas.map(f => { const r = crea('tr'); r.append(...f.map(c => { const d = crea('td'); d.append(...[c].flat()); return d; })); return r; })); return t; };

  function pinta() {
    const { cuentas, salas, avisos } = datos, de = id => cuentas.find(c => c.id === id), activas = cuentas.filter(c => c.activa).length;
    const secciones = [];
    if (avisos.length || enlaces.size) {
      const s = crea('section'); s.append(crea('h2', '', 'Contraseñas olvidadas'));
      for (const a of avisos) { const d = crea('div', 'tarjeta linea'); d.append(crea('span', '', `${de(a.cuenta)?.nombre} (${de(a.cuenta)?.codigo}) quiere cambiar su contraseña, ${hace(a.cuando)}.`), enlace(a.cuenta), mando('Descartar', hace_('descartar', { cuenta: a.cuenta }))); s.append(d); }
      for (const [id, l] of enlaces) { const d = crea('div', 'tarjeta'), i = crea('input'), f = crea('div', 'linea'); i.value = l.url; i.readOnly = true; i.style.flex = 1; i.onfocus = () => i.select(); i.setAttribute('aria-label', 'Enlace'); f.append(i, mando('Copiar', () => copia(l.url), { clase: '' }), mando('Quitar', async () => { enlaces.delete(id); pinta(); })); d.append(crea('p', '', `Enlace para ${l.nombre}. ${id === cuentas.find(c => c.admin)?.id ? 'Se abre y se escribe la contraseña nueva' : 'Hay que enviárselo a esa persona'}; vale un día y una sola vez.`), f); s.append(d); }
      secciones.push(s);
    }
    const S = crea('section'), f = crea('form', 'linea'), n = crea('input'), b = crea('button', '', 'Crear sala');
    n.placeholder = 'Nombre de la sala'; n.maxLength = 40; n.required = true; n.setAttribute('aria-label', 'Nombre de la sala'); f.append(n, b); f.onsubmit = e => { e.preventDefault(); hace_('crearsala', { nombre: n.value })(); };
    S.append(crea('h2', '', 'Salas de voz'), f, ...salas.map(q => {
      const d = crea('div', 'tarjeta'), l = crea('div', 'linea'), cod = q.codigo.slice(0, 4) + '-' + q.codigo.slice(4); d.style.marginTop = '10px';
      l.append(crea('b', '', q.nombre), crea('span', 'nota', 'Código para entrar:'), crea('span', 'codigo', cod), mando('Copiar', () => copia(cod), { clase: '' }), mando('Cambiar código', hace_('codigosala', { sala: q.id })), mando('Borrar sala', hace_('borrarsala', { sala: q.id }), { peligro: 'sala ' + q.id }));
      d.append(l, q.miembros.length ? tabla(['Persona', 'Desde', 'Permisos'], q.miembros.map(m => {
        const c = de(m.cuenta), k = cambio => hace_('miembro', { sala: q.id, cuenta: m.cuenta, cambio });
        return [`${c?.nombre} (${c?.codigo})`, hace(m.desde), m.fuera ? [crea('span', 'bloqueada', 'Fuera de la sala '), mando('Readmitir', k({ fuera: false }))] : [mando(m.mudo ? 'Dejar que hable' : 'Silenciar', k({ mudo: !m.mudo })), mando(m.sinchat ? 'Dejar que escriba' : 'Prohibir escribir', k({ sinchat: !m.sinchat })), mando('Sacar', k({ fuera: true }))]];
      })) : crea('p', 'nota', 'Nadie ha puesto todavía el código.')); return d;
    }));
    const C = crea('section'); C.append(crea('h2', '', `Cuentas: ${cuentas.length}, ${activas} ${activas === 1 ? 'activa' : 'activas'} ahora`), tabla(['Usuario', 'Estado', 'Creada', 'Versión', ''], cuentas.map(c => [
      [crea('b', '', c.nombre), crea('span', 'nota', ' ' + c.codigo)], c.bloqueada ? crea('span', 'bloqueada', 'Bloqueada') : c.activa ? crea('span', 'activa', c.en ? 'En ' + c.en : 'Activa ahora') : c.vista ? 'Vista ' + hace(c.vista) : 'Sin usar todavía', new Date(c.creada).toLocaleDateString('es'), c.version || '',
      c.admin ? ['Administrador ', enlace(c.id)] : [enlace(c.id), mando(c.bloqueada ? 'Desbloquear' : 'Bloquear', hace_('bloquear', { cuenta: c.id, si: !c.bloqueada })), mando('Eliminar', hace_('eliminar', { cuenta: c.id }), { peligro: 'cuenta ' + c.id })]])),
      crea('p', 'nota', descargas));
    raiz.replaceChildren(crea('h1', '', 'Administración'), ...secciones, S, C);
  }
  const enlace = cuenta => mando('Cambiar contraseña', hace_('enlace', { cuenta }, r => enlaces.set(cuenta, { nombre: r.nombre, url: yo.servidor.replace(/^ws/, 'http') + '/cambiar#' + r.enlace })));
  let descargas = '', quieta = false;
  async function trae() { const d = await api(yo, 'admin/panel'); if (d.mal) return avisa(d.mal, true); datos = d; pinta(); }
  // Quien lo ha descargado sin crear cuenta no se puede saber; cuantas veces, si: lo cuenta la pagina de donde se baja.
  fetch('https://api.github.com/repos/JuanArangoPuentes/vigilante-lol/releases?per_page=100').then(r => r.json()).then(l => { const n = l.flatMap(r => r.assets).reduce((a, x) => a + x.download_count, 0); descargas = `El instalador se ha descargado ${n.toLocaleString('es')} veces, contando las actualizaciones.`; if (datos) pinta(); }).catch(() => {});
  raiz.addEventListener('focusin', e => { quieta = e.target.tagName === 'INPUT'; }); raiz.addEventListener('focusout', () => { quieta = false; });
  await trae(); setInterval(() => { if (!document.hidden && !quieta && !seguro) trae(); }, 20_000);
}
