// Por donde se entra al servidor: lo que pide el programa, lo que pide la ventana y la pagina para cambiar la contraseña.
// Igual en Cloudflare y en las pruebas; "mundo" es lo que cambia: { central, buscar(cuenta, q), avisar(orden) }.
export const PUBLICAS = new Set(['registrar', 'entrar', 'salir', 'latido', 'olvido', 'quien', 'cambiar', 'unirse', 'guardar', 'traer']);
/** Lo mas largo que se acepta en cada una. */
export const LARGO = que => que === 'guardar' ? 1 << 20 : 1 << 16;

/** @param que lo que va detras de /api/ */
export async function atender(que, d, ip, mundo) {
  try {
    if (!d || typeof d !== 'object') return { mal: 'Petición no válida.' };
    if (PUBLICAS.has(que)) return mundo.central[que]({ ...d, ip });
    if (que === 'buscar') { const c = mundo.central.de(d.sesion); return c ? await mundo.buscar(c.id, d.q) : { mal: 'Hay que volver a entrar.', fuera: true }; }
    if (!que.startsWith('admin/')) return { mal: 'Eso no existe.' };
    const { avisa, ...r } = mundo.central.admin(que.slice(6), d);
    for (const o of avisa ?? []) await mundo.avisar(o);         // quien este en la sala se entera al momento
    return r;
  } catch (e) { console.error('api', que, e); return { mal: 'Petición no válida.' }; }
}

/** Solo contestan al programa, a la ventana que sirve en el propio equipo y a la pagina de la contraseña. */
export const deCasa = (origen, propio) => !origen || origen === propio || /^http:\/\/127\.0\.0\.1:\d+$/.test(origen);

export const PAGINA = `<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><meta name="robots" content="noindex"><title>Cambiar la contraseña</title>
<style>:root{color-scheme:dark}body{box-sizing:border-box;margin:0;min-height:100vh;display:grid;place-content:center;background:#0a0a0a;color:#fff;font:16px/1.5 "Segoe UI",system-ui,sans-serif;padding:20px}main{width:min(380px,calc(100vw - 40px));display:grid;gap:14px}h1{font-size:22px;margin:0}p{margin:0;color:#a8a8a8}label{display:grid;gap:5px;color:#a8a8a8}input,button{font:inherit;color:#fff;background:#181818;border:1px solid #343434;border-radius:4px;padding:10px 12px}input:read-only{color:#a8a8a8}button{background:#484848;border-color:#787878;cursor:pointer}#mal{color:#ffb3ab}#mal:empty{display:none}</style>
<main><h1>Panas crew game boost</h1><p id="dice">Comprobando el enlace…</p><form id="f" hidden><div style="display:grid;gap:14px"><label>Usuario<input id="n" readonly autocomplete="username"></label><label>Contraseña nueva<input id="a" type="password" minlength="4" maxlength="100" required autocomplete="new-password"></label><label>Repítela<input id="b" type="password" maxlength="100" required autocomplete="new-password"></label><p id="mal" role="alert"></p><button>Aceptar</button></div></form></main><script src="cambiar.js"></script></html>`;
// La misma cuenta que hace el programa con la contraseña (Cuenta.cs): al servidor nunca llega ella, solo el resultado.
export const GUION = `const $=i=>document.getElementById(i),enlace=location.hash.slice(1);history.replaceState(null,'',location.pathname);
const pide=(que,d)=>fetch('/api/'+que,{method:'POST',body:JSON.stringify(d)}).then(r=>r.json()).catch(()=>({mal:'No hay conexión con el servidor.'}));
const estira=async(nombre,clave)=>{const t=new TextEncoder(),i=nombre.normalize('NFKD').replace(/[\\u0300-\\u036f]/g,'').replace(/[A-Z]/g,c=>c.toLowerCase()),k=await crypto.subtle.importKey('raw',t.encode(clave),'PBKDF2',false,['deriveBits']);return Array.from(new Uint8Array(await crypto.subtle.deriveBits({name:'PBKDF2',hash:'SHA-256',salt:t.encode('panas-cuenta:'+i),iterations:600000},k,256)),b=>b.toString(16).padStart(2,'0')).join('')};
(async()=>{const q=await pide('quien',{enlace});if(q.mal)return $('dice').textContent=q.mal;$('dice').textContent='Escribe la contraseña nueva para esta cuenta.';$('n').value=q.nombre;$('f').hidden=false;$('a').focus();
$('f').onsubmit=async e=>{e.preventDefault();if($('a').value!==$('b').value)return $('mal').textContent='Las dos contraseñas no son iguales.';$('mal').textContent='';const r=await pide('cambiar',{enlace,clave:await estira(q.nombre,$('a').value)});if(r.mal)return $('mal').textContent=r.mal;$('f').remove();$('dice').textContent='Listo. Ya se puede entrar en el programa con el usuario '+r.nombre+' y la contraseña nueva.'}})();`;
const CSP = "default-src 'none'; style-src 'unsafe-inline'; script-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
/** @returns [tipo, texto, cabeceras] o null */
export const pagina = ruta => ruta === '/cambiar' ? ['text/html; charset=utf-8', PAGINA, { 'Content-Security-Policy': CSP, 'Referrer-Policy': 'no-referrer', 'Cache-Control': 'no-store' }] : ruta === '/cambiar.js' ? ['text/javascript; charset=utf-8', GUION, {}] : null;
