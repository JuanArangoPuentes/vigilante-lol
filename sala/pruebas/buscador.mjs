// La reserva para buscar en YouTube: recuerda lo buscado, reparte las busquedas gratis y no se rompe si no hay clave o falla.
import { buscar, POR_DIA, POR_PERSONA } from '../servidor/buscador.js';
import { memoria } from './servidor.mjs';
let mal = 0, pedidas = 0, va = true, duran = true;
const ver = (que, ok) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que); if (!ok) mal++; };
const pide = async u => { if (/\/videos\?/.test(u)) return duran ? Response.json({ items: [{ id: 'abcdefghijk', contentDetails: { duration: 'PT1H3M33S' } }] }) : new Response('', { status: 500 }); pedidas++; return va ? Response.json({ items: [{ id: { videoId: 'abcdefghijk' }, snippet: { title: 'Rock &amp; Roll &#39;24 &quot;en vivo&quot;', channelTitle: 'Alguien - Topic' } }, { id: { channelId: 'x' } }] }) : new Response('', { status: 403 }); };
const sql = memoria(), hoy = Date.UTC(2026, 11, 24, 20), pregunta = (quien, q, t = hoy) => buscar(sql, quien, q, 'clave', t, pide);
let r = await pregunta('A', 'Rock  AND roll'); ver('encuentra, con las letras bien puestas', r.l.length === 1 && r.l[0].titulo === `Rock & Roll '24 "en vivo"` && r.l[0].artista === 'Alguien' && r.l[0].ref === 'abcdefghijk' && r.l[0].dura === 3813);
duran = false; r = await buscar(memoria(), 'A', 'rock', 'clave', hoy, pide); ver('y si no sabe lo que duran, también', r.l[0].dura === 0); pedidas = 1;
await pregunta('B', ' rock and ROLL '); ver('lo ya buscado no se vuelve a gastar', pedidas === 1);
for (let i = 0; i < 40; i++) await pregunta('A', 'cancion ' + i); ver('una persona no puede gastarlas todas', pedidas === POR_PERSONA && (await pregunta('A', 'otra mas')).por === 'gastadas');
for (let p = 0; p < 8; p++) for (let i = 0; i < 20; i++) await pregunta('P' + p, `p${p} ${i}`); ver('ni entre todos pasarse de lo gratis', pedidas === POR_DIA);
ver('al día siguiente hay otra vez', !!(await pregunta('A', 'mañana', hoy + 86_400_000)).l);
va = false; ver('si YouTube falla, lo dice', (await pregunta('B', 'algo', hoy + 86_400_000)).por === 'fallo');
ver('sin clave, también', (await buscar(memoria(), 'A', 'algo', '')).por === 'sinclave' && (await pregunta('A', ' ')).l.length === 0);
process.exit(mal ? 1 : 0);
