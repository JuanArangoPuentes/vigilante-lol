// Por donde se entra al servidor: lo que pide el programa, lo que pide la ventana y la pagina para cambiar la contraseña.
// Igual en Cloudflare y en las pruebas; "mundo" es lo que cambia: { central, buscar(cuenta, q), avisar(orden) }.
export const PUBLICAS = new Set(['registrar', 'entrar', 'salir', 'latido', 'olvido', 'quien', 'cambiar', 'unirse', 'guardar', 'traer']);
/** Lo mas largo que se acepta en cada una. */
export const LARGO = que => que === 'guardar' ? 1 << 20 : 1 << 16;

/** Con IPv6 cada casa tiene miles de millones de direcciones. Para contar intentos vale la red: los cuatro primeros grupos. */
export const redDe = ip => { if (!ip.includes(':')) return ip; const [a, b] = ip.toLowerCase().split('::').map(x => x ? x.split(':') : []); return [...a, ...Array(b ? Math.max(0, 8 - a.length - b.length) : 0).fill('0'), ...(b ?? [])].slice(0, 4).join(':'); };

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
  } catch (e) { console.error('api', que, e); return { mal: 'El servidor no ha podido hacerlo. Hay que probar más tarde.' }; }
}

/** Solo contestan al programa, a la ventana que sirve en el propio equipo y a la pagina de la contraseña. */
export const deCasa = (origen, propio) => !origen || origen === propio || /^http:\/\/127\.0\.0\.1:\d+$/.test(origen);

export const PAGINA = `<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><meta name="robots" content="noindex"><title>Cambiar la contraseña</title>
<style>:root{color-scheme:dark}*{box-sizing:border-box}body{margin:0;min-height:100vh;display:grid;place-content:center;background:#0a0a0a;color:#f5f5f5;font:15px/1.5 "Segoe UI",system-ui,sans-serif;padding:20px}main{width:min(400px,calc(100vw - 40px));display:grid;gap:14px}h1{font:600 28px/1.15 Bahnschrift,"Segoe UI",system-ui,sans-serif;font-stretch:87.5%;margin:0}p{margin:0;color:#ababab}form>div{display:grid;gap:14px;padding-top:8px}label{display:grid;gap:5px;color:#ababab}input,button{height:44px;border-radius:0;font:inherit}input{width:100%;color:#f5f5f5;background:#101010;border:1px solid #707070;padding:0 12px}input:read-only{color:#ababab;background:#141414;border-color:#333}button{border:0;color:#0b0b0b;background:linear-gradient(300deg,#0000 11px,#cf63ff 11.7px);font:600 17px Bahnschrift,"Segoe UI",system-ui,sans-serif;font-stretch:87.5%;cursor:pointer}button:hover{background:linear-gradient(300deg,#0000 11px,#e09aff 11.7px)}button:disabled{color:#ababab;background:#1e1e1e;cursor:default}:focus-visible{outline:2px solid #fff;outline-offset:2px}#mal{padding:10px 12px;color:#f5f5f5;background:#2a1210;border:1px solid #ff5c4f}#mal:empty{display:none}</style>
<main><h1>Panas crew game boost</h1><p id="dice">Comprobando el enlace…</p><form id="f" hidden><div><label>Usuario<input id="n" readonly autocomplete="username"></label><label>Contraseña nueva<input id="a" type="password" minlength="4" maxlength="100" required autocomplete="new-password"></label><label>Repítela<input id="b" type="password" maxlength="100" required autocomplete="new-password"></label><p id="mal" role="alert"></p><button id="va">Aceptar</button></div></form></main><script src="cambiar.js"></script></html>`;
// La misma cuenta que hace el programa con la contraseña (Cuenta.cs): al servidor nunca llega ella, solo el resultado.
export const GUION = `const $=i=>document.getElementById(i);let guarda={};try{guarda=sessionStorage;guarda.enlace=location.hash.slice(1)||guarda.enlace||''}catch{guarda={enlace:location.hash.slice(1)}}
const enlace=guarda.enlace;history.replaceState(null,'',location.pathname);addEventListener('hashchange',()=>location.reload());
const pide=(que,d,corte='No hay conexión con el servidor.')=>fetch('/api/'+que,{method:'POST',body:JSON.stringify(d)}).then(r=>r.json()).catch(e=>({mal:e instanceof SyntaxError?'El servidor no puede atender ahora mismo. Prueba más tarde.':corte}));
const estira=async(nombre,clave)=>{const t=new TextEncoder(),i=nombre.normalize('NFKD').replace(/[\\u0300-\\u036f]/g,'').replace(/[A-Z]/g,c=>c.toLowerCase()),k=await crypto.subtle.importKey('raw',t.encode(clave),'PBKDF2',false,['deriveBits']);return Array.from(new Uint8Array(await crypto.subtle.deriveBits({name:'PBKDF2',hash:'SHA-256',salt:t.encode('panas-cuenta:'+i),iterations:600000},k,256)),b=>b.toString(16).padStart(2,'0')).join('')};
(async()=>{if(!enlace)return $('dice').textContent='Falta el enlace. Hay que abrir el que ha enviado el administrador.';const q=await pide('quien',{enlace});if(q.mal)return $('dice').textContent=q.mal;$('dice').textContent='Escribe la contraseña nueva para esta cuenta.';$('n').value=q.nombre;$('f').hidden=false;$('a').focus();
$('f').onsubmit=async e=>{e.preventDefault();if($('a').value!==$('b').value)return $('mal').textContent='Las dos contraseñas no son iguales.';$('mal').textContent='';const b=$('va');b.disabled=true;b.textContent='Un momento…';let r;try{r=await pide('cambiar',{enlace,clave:await estira(q.nombre,$('a').value)},'No se sabe si se ha guardado: prueba a entrar en el programa con la contraseña nueva.')}finally{b.disabled=false;b.textContent='Aceptar'}if(r.mal)return $('mal').textContent=r.mal;guarda.enlace='';$('f').remove();$('dice').textContent='Listo. Ya se puede entrar en el programa con el usuario '+r.nombre+' y la contraseña nueva.'}})();`;
const CSP = "default-src 'none'; style-src 'unsafe-inline'; script-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

// El reproductor oficial de YouTube. Solo se deja poner en una pagina que tenga direccion en internet, y la ventana del programa la
// sirve cada equipo: esta hace de marco. No le toca nada: le pasa lo que dice la ventana (tele.js) y le cuenta por donde va. Fuera de
// esa ventana no se abre. Los programas ya instalados tambien la usan: lo que aqui se dicen no puede cambiar, solo crecer.
export const MARCO = `<!doctype html><html lang="es"><meta charset="utf-8"><meta name="robots" content="noindex"><title>Reproductor</title><style>html,body,#yt{display:block;width:100%;height:100%;margin:0;border:0;overflow:hidden;background:#000}</style><div id="yt"></div><script src="reproductor.js"></script></html>`;
export const GUION_MARCO = `let r=null,lista=false,n=0,pide=null,vol=100;const di=m=>parent.postMessage(m,'*');
const como=()=>{const d=r.getVideoData?.();return{e:r.getPlayerState(),seg:r.getCurrentTime()||0,dura:r.getDuration()||0,ref:d?.video_id||'',vivo:!!d?.isLive}};
function pon(){if(!pide||!window.YT?.Player||r&&!lista)return;const m=pide;pide=null;n=m.n;
if(r){if(m.t==='pon')r.loadVideoById({videoId:m.ref,...(m.seg>0&&{startSeconds:m.seg})});return}
r=new YT.Player('yt',{width:'100%',height:'100%',videoId:m.ref,playerVars:{autoplay:m.t==='pon'?1:0,controls:0,disablekb:1,fs:0,rel:0,playsinline:1,iv_load_policy:3,...(m.seg>=1&&{start:Math.floor(m.seg)}),origin:location.origin},events:{
onReady(){lista=true;r.unMute();r.setVolume(vol);di({t:'lista',n});pon()},onStateChange(e){di({t:'estado',n,...como(),e:e.data})},onError(e){di({t:'error',n,por:e.data})},onAutoplayBlocked(){di({t:'mudo',n})}}})}
window.onYouTubeIframeAPIReady=pon;
addEventListener('message',e=>{const m=e.data;if(e.source!==parent||!m)return;
if(m.t==='pon'||m.t==='abre'){pide=m;pon()}else if(m.t==='vol'){vol=m.v;if(lista)r.setVolume(vol)}else if(m.t==='mira')di({t:'va',n,x:m.x,...(lista&&como())});
else if(lista)({sigue(){r.playVideo()},para(){r.pauseVideo()},ir(){r.seekTo(m.seg,true)},ritmo(){r.setPlaybackRate(m.v)}})[m.t]?.()});
const s=document.createElement('script');s.src='https://www.youtube.com/iframe_api';s.onerror=()=>di({t:'nollega'});document.head.append(s);di({t:'hola'});`;
const CSP_MARCO = "default-src 'none'; style-src 'unsafe-inline'; script-src 'self' https://www.youtube.com; frame-src https://www.youtube.com; base-uri 'none'; form-action 'none'; frame-ancestors http://127.0.0.1:*";

const RATO = { 'Cache-Control': 'public, max-age=3600' }, PAGINAS = {
  '/cambiar': ['text/html; charset=utf-8', PAGINA, { 'Content-Security-Policy': CSP, 'Referrer-Policy': 'no-referrer', 'Cache-Control': 'no-store' }],
  '/cambiar.js': ['text/javascript; charset=utf-8', GUION, {}],
  '/reproductor': ['text/html; charset=utf-8', MARCO, { 'Content-Security-Policy': CSP_MARCO, 'Referrer-Policy': 'strict-origin-when-cross-origin', ...RATO }],          // YouTube quiere saber en que pagina esta
  '/reproductor.js': ['text/javascript; charset=utf-8', GUION_MARCO, RATO]
};
/** @returns [tipo, texto, cabeceras] o null */
export const pagina = ruta => Object.hasOwn(PAGINAS, ruta) ? PAGINAS[ruta] : null;
