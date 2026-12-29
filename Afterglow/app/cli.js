/* Afterglow cli: vraagt zoekresultaten, platen, artiesten, playlists en je bibliotheek op via de bediening die bij de Spotify-app zelf hoort.
   Springt in zodra Spotify's server Afterglow niet toelaat, en geeft antwoorden in dezelfde vorm terug. */
'use strict';
(() => {
  const host = window.chrome?.webview; if (!host?.addEventListener) return;
  let n = 0, has = true; const wait = new Map(), ent = new Map(), memo = new Map();
  host.addEventListener('message', (e) => { const m = e.data; if (m?.t !== 'clidone') return; if (m.has === false) CLI.has = has = false; const f = wait.get(m.id); wait.delete(m.id); let j = null; if (m.ok) { try { j = JSON.parse(m.o); } catch { j = { tekst: m.o || '' }; } } f?.(j); });
  const ask = (...a) => (has ? new Promise((ok) => { const id = 'c' + (++n); wait.set(id, ok); host.postMessage({ t: 'cli', id, a: [...a.map(String), '--format', 'json'] }); setTimeout(() => { if (wait.delete(id)) ok(null); }, 17000); }) : Promise.resolve(null));
  const once = (k, f, ttl = 60000) => { const c = memo.get(k); if (c && Date.now() - c.t < ttl) return c.p; const p = f(); memo.set(k, { p, t: Date.now() }); p.then((x) => { if (!x) memo.delete(k); }); return p; };

  /* ---------- omzetten naar de vorm die de rest van de app kent ---------- */
  const idOf = (u) => String(u || '').split(':').pop(), date = (d) => String(d || '').split('-').map((x, i) => (i ? x.padStart(2, '0') : x)).join('-');
  function pics(s) {
    s = String(s || ''); const h = /([0-9a-f]{40})$/.exec(s)?.[1], at = (p, w) => ({ url: 'https://i.scdn.co/image/' + p, width: w, height: w }); if (!s) return [];
    if (/^https:\/\/mosaic\.scdn\.co\/\d+\//.test(s)) return [640, 300, 60].map((w) => ({ url: s.replace(/\.co\/\d+\//, `.co/${w}/`), width: w, height: w }));
    if (h && (/^spotify:image:/.test(s) || /\/\/i\.scdn\.co\//.test(s))) { const rest = h.slice(16); return h.startsWith('ab67616d') ? [at('ab67616d0000b273' + rest, 640), at('ab67616d00001e02' + rest, 300), at('ab67616d00004851' + rest, 64)] : h.startsWith('ab676161') ? [at('ab6761610000e5eb' + rest, 640), at('ab67616100005174' + rest, 320), at('ab6761610000f178' + rest, 160)] : [at(h, 300)]; }
    return /^https:/.test(s) ? [{ url: s, width: 300, height: 300 }] : [];
  }
  const FIELDS = 'duration,release_date,total_plays,copyright,followers';
  async function look(uris) { // alle gegevens bij een rij Spotify-links, met zijn vijftigen tegelijk
    const need = [...new Set(uris)].filter((u) => u && !ent.has(u)), parts = []; for (let i = 0; i < need.length; i += 50) parts.push(need.slice(i, i + 50));
    await Promise.all(parts.map(async (p) => { const j = await ask('lookup', ...p, '--fields', FIELDS); (j?.entities || []).forEach((e) => { e.m = Object.fromEntries((e.metadata || []).map((x) => [x.field, x.value])); ent.set(e.uri, e); }); }));
    if (ent.size > 6000) for (const k of [...ent.keys()].slice(0, 2000)) ent.delete(k); return uris.map((u) => ent.get(u));
  }
  const by = (e, x) => (e?.contributors?.length ? e.contributors.map((c) => ({ id: idOf(c.uri), uri: c.uri, name: c.name, type: 'artist' })) : (x?.artists || []).map((name) => ({ name })));
  const LP = 24 * 60000; // korter dan 24 minuten noemen we een single of EP
  const toTrack = (x, e = ent.get(x.uri)) => { const im = pics(e?.image_url || x.image), a = by(e, x); return { id: idOf(x.uri), uri: x.uri, type: 'track', name: e?.name || x.name, duration_ms: +(e?.m.duration || 0), artists: a, plays: +(e?.m.total_plays || 0), album: { id: e?.parent ? idOf(e.parent.uri) : '', uri: e?.parent?.uri || '', name: e?.parent?.name || x.album || '', type: 'album', artists: a.slice(0, 1), release_date: date(e?.m.release_date), images: im } }; };
  const toAlbum = (x, e = ent.get(x.uri)) => { const d = +(e?.m.duration || 0); return { id: idOf(x.uri), uri: x.uri, type: 'album', name: e?.name || x.name, album_type: d && d < LP ? 'single' : 'album', artists: by(e, x), release_date: date(e?.m.release_date), images: pics(e?.image_url || x.image), copyrights: e?.m.copyright ? [{ text: e.m.copyright, type: 'C' }] : [] }; };
  const toArtist = (x, e = ent.get(x.uri)) => ({ id: idOf(x.uri), uri: x.uri, type: 'artist', name: e?.name || x.name, images: pics(e?.image_url || x.image), genres: [], followers: { total: +(e?.m.followers || 0) } });
  const toList = (x, e = ent.get(x.uri)) => { const o = e?.contributors?.[0]; return { id: idOf(x.uri), uri: x.uri, type: 'playlist', name: e?.name || x.name, description: e?.description || '', images: pics(e?.image_url || x.image), owner: { id: o ? idOf(o.uri) : '', display_name: o?.name || x.author || '' } }; };
  const page = (a, lim, o = 0, total = a.length) => ({ items: a, total, limit: lim, offset: o, next: null });

  /* ---------- lezen ---------- */
  async function search(q, types, lim, off) {
    const who = /^\s*artist:\s*["“]?([^"”]+)["”]?\s*$/.exec(q)?.[1], T = { track: 'tracks', album: 'albums', artist: 'artists', playlist: 'playlists' }; q = q.replace(/\b(artist|album|track|year|genre):/g, ' ').replace(/["“”]/g, ' ').replace(/\s+/g, ' ').trim().replace(/^-+/, ''); if (!q) return null;
    types = types.filter((t) => T[t]); const want = (t) => Math.min(50, who && t === 'track' ? 50 : off + (lim === 10 && (t === 'track' || t === 'album') ? 20 : lim)), got = await Promise.all(types.map((t) => ask('search', q, '--type', t, '--limit', want(t)))); if (got.every((x) => !x)) return null;
    const l = {}; types.forEach((t, i) => { l[t] = (got[i]?.[T[t]] || []).filter((x) => x?.uri); }); await look([...(l.track || []), ...(l.album || [])].map((x) => x.uri));
    if (who && l.track) { const N = (s) => s.toLowerCase(); l.track = l.track.map((x) => ({ x, t: toTrack(x) })).filter(({ t }) => t.artists.some((a) => N(a.name) === N(who.trim()))).sort((a, b) => b.t.plays - a.t.plays).map((r) => r.x); }
    const out = {}, F = { track: toTrack, album: toAlbum, artist: toArtist, playlist: toList }; types.forEach((t) => { out[T[t]] = page(l[t].slice(off).map((x) => F[t](x)), lim, off); }); return out;
  }
  const raw = (uri, o = 0, k = 100) => once(`get ${uri} ${o} ${k}`, () => ask('playlist', 'get', uri, '--limit', k, '--offset', o));
  async function rows(uri, max = 500) { // alle nummers van een plaat of playlist
    const g = await raw(uri); if (!g?.tracks) return null; const l = [...g.tracks]; while (l.length < Math.min(g.track_count || 0, max)) { const m = (await raw(uri, l.length))?.tracks || []; if (!m.length) break; l.push(...m); } return { g, l };
  }
  async function album(id) {
    const u = 'spotify:album:' + id, [r] = await Promise.all([rows(u), look([u])]); if (!r?.l.length) return null; const l = r.l.filter((t) => t.uri); await look(l.map((t) => t.uri));
    const a = { ...toAlbum({ uri: u, name: r.g.name }), total_tracks: r.g.track_count || l.length }, ms = l.reduce((s, t) => s + +(ent.get(t.uri)?.m.duration || 0), 0); a.album_type = a.total_tracks >= 7 || ms >= LP ? 'album' : 'single'; if (!a.artists.length) a.artists = (l[0].artists || []).slice(0, 1).map((name) => ({ name }));
    return { ...a, tracks: page(l.map((t, i) => { const { album: _, ...x } = toTrack(t); return { ...x, track_number: i + 1, disc_number: 1 }; }), 50, 0, a.total_tracks) };
  }
  const artistAlbums = (id) => once('disc ' + id, async () => {
    const u = 'spotify:artist:' + id, [e] = await look([u]); if (!e) return null; const j = await ask('search', e.name.replace(/^-+/, ''), '--type', 'album', '--limit', 50); if (!j) return null; const l = (j.albums || []).filter((x) => x?.uri); await look(l.map((x) => x.uri));
    return l.map((x) => toAlbum(x)).filter((a) => a.artists.some((x) => x.id === id)).sort((a, b) => (b.release_date || '').localeCompare(a.release_date || ''));
  }, 600000);
  async function playlist(id, o = null) {
    const u = 'spotify:playlist:' + id, [g] = await Promise.all([raw(u, o || 0), look([u])]); if (!g) return null; const l = (g.tracks || []).filter((t) => t?.uri); await look(l.map((t) => t.uri).filter((x) => /^spotify:track:/.test(x)));
    const it = page(l.map((t) => { const x = toTrack(t); if (!/^spotify:track:/.test(t.uri)) x.type = 'episode'; return { added_at: '', item: x, track: x }; }), 100, o || 0, g.track_count); if (o != null) return it;
    const p = toList({ uri: u, name: g.name }); if (!p.owner.id) p.owner = { id: g.owner, display_name: g.owner }; return { ...p, description: g.description || p.description, public: g.is_public, collaborative: g.collaborative, snapshot_id: '', items: it, tracks: it };
  }
  async function shelf(type, lim, o) { const j = await ask('library', 'list', '--type', type, '--limit', lim, '--offset', o); if (!j?.items) return null; await look(j.items.map((x) => x.uri)); return { l: j.items, total: j.total ?? j.items.length }; }
  async function queue() { const j = await ask('queue', 'list'); if (!j?.next_tracks) return null; const l = j.next_tracks.filter((t) => /^spotify:track:/.test(t.uri)).slice(0, 40); await look(l.map((t) => t.uri)); return { currently_playing: null, queue: l.map((t) => toTrack({ ...t, artists: [t.artist] })) }; }
  async function now() { const c = (await ask('now-playing'))?.currently_playing; if (!/^spotify:track:/.test(c?.uri || '')) return null; const [e] = await look([c.uri]); return e ? { item: toTrack({ uri: c.uri, name: e.name }), context: c.context_description || '', playing: !!c.is_playing } : null; }
  const KIND = { computer: 'Computer', smartphone: 'Smartphone', speaker: 'Speaker', tv: 'TV', tablet: 'Tablet', avr: 'AVR', automobile: 'Automobile', game_console: 'GameConsole', cast_audio: 'CastAudio' };
  async function read(path) {
    const u = new URL('https://x' + path), p = u.pathname, q = u.searchParams, lim = +(q.get('limit') || 20), o = +(q.get('offset') || 0); let m;
    if (p === '/search') return search(q.get('q') || '', (q.get('type') || 'track').split(','), lim, o);
    if ((m = /^\/albums\/(\w+)$/.exec(p))) return album(m[1]);
    if ((m = /^\/artists\/(\w+)$/.exec(p))) { const x = 'spotify:artist:' + m[1], [e] = await look([x]); return e ? toArtist({ uri: x }) : null; }
    if ((m = /^\/artists\/(\w+)\/albums$/.exec(p))) { const g = (q.get('include_groups') || 'album,single').split(','), all = await artistAlbums(m[1]); if (!all) return null; const l = all.filter((a) => g.includes(a.album_type)); return page(l.slice(o, lim === 10 && !o ? 50 : o + lim), lim, o, l.length); }
    if ((m = /^\/playlists\/(\w+)(?:\/(items|tracks))?$/.exec(p))) return playlist(m[1], m[2] ? o : null);
    if (p === '/me') { const j = await ask('me'); return j?.username ? { id: j.username, display_name: j.display_name, country: j.country, product: j.product, type: 'user', uri: 'spotify:user:' + j.username, images: [] } : null; }
    if (p === '/me/albums') { const s = await shelf('album', lim, o); return s && page(s.l.map((x) => ({ added_at: '', album: toAlbum(x) })), lim, o, s.total); }
    if (p === '/me/playlists') { const s = await shelf('playlist', lim, o); return s && page(s.l.map((x) => toList(x)), lim, o, s.total); }
    if (p === '/me/following') { const s = await shelf('artist', lim, o); return s && { artists: { ...page(s.l.map((x) => toArtist(x)), lim, o, s.total), cursors: { after: null } } }; }
    if (p === '/me/library/contains') { const l = (q.get('uris') || '').split(',').filter(Boolean); if (!l.length || l.some((x) => !/^spotify:\w+:\w+$/.test(x))) return null; const c = (await ask('library', 'contains', ...l))?.contains; return c ? l.map((x) => !!c[x]) : null; }
    if (p === '/me/player/queue') return queue();
    if (p === '/me/player/devices') { const j = await ask('devices', 'list'); return j?.devices ? { devices: j.devices.map((d) => ({ id: d.device_id, name: d.name, type: KIND[d.device_type] || d.device_type, is_active: !!d.is_active, volume_percent: d.volume, supports_volume: true })) } : null; }
    return null;
  }

  /* ---------- wijzigen: hartjes, volgen, wachtrij, playlists, apparaten ---------- */
  async function write(method, path, d = {}) {
    const u = new URL('https://x' + path), p = u.pathname, q = u.searchParams; let m; d = d || {};
    if (p === '/me/library' && method !== 'POST') { const l = (q.get('uris') || '').split(',').filter(Boolean); return l.length ? ask('library', method === 'PUT' ? 'add' : 'remove', ...l) : null; }
    if (p === '/me/player/queue' && method === 'POST') return ask('queue', 'add', q.get('uri') || '');
    if (p === '/me/player' && method === 'PUT' && d.device_ids?.[0]) return ask('devices', 'transfer', d.device_ids[0]);
    if (p === '/me/playlists' && method === 'POST') { const j = await ask('playlist', 'create', d.name, ...(d.description ? ['--description', d.description] : [])), id = /spotify:playlist:(\w+)/.exec(JSON.stringify(j || ''))?.[1]; return id ? { id, uri: 'spotify:playlist:' + id, name: d.name } : null; }
    if (!(m = /^\/playlists\/(\w+)(\/(?:items|tracks))?$/.exec(p))) return null; const pl = 'spotify:playlist:' + m[1], drop = () => { for (const k of memo.keys()) if (k.includes(pl)) memo.delete(k); }; let r = null;
    if (!m[2] && method === 'PUT' && d.name) { r = await ask('playlist', 'update', pl, '--name', d.name); ent.delete(pl); }
    else if (m[2] && method === 'POST' && d.uris?.length) r = await ask('playlist', 'add', pl, ...d.uris);
    else if (m[2] && method === 'DELETE') { drop(); const all = (await rows(pl, 5000))?.l || [], del = new Set((d.items || d.tracks || []).map((x) => x.uri)), at = all.map((t, i) => (del.has(t.uri) ? i : -1)).filter((i) => i >= 0); r = at.length ? await ask('playlist', 'remove', pl, '--positions', at.join(',')) : null; }
    else if (m[2] && method === 'PUT' && d.range_start != null) { drop(); const from = d.range_start, to = d.insert_before, t = (await rows(pl, 5000))?.l[from]; r = t ? await ask('playlist', 'add', pl, t.uri, '--position', to) : null; if (r) r = await ask('playlist', 'remove', pl, '--positions', to <= from ? from + 1 : from); }
    drop(); return r;
  }
  async function run(method, path, data) {
    if (!has) return null; let j = null; try { j = method === 'GET' ? await read(path) : await write(method, path, data); } catch (e) { console.warn('cli', path.split('?')[0], e); }
    return j ? new Response(JSON.stringify(j), { status: 200, headers: { 'Content-Type': 'application/json' } }) : null;
  }
  // het eerste nummer van een plaat of playlist
  const first = (uri) => once('eerste ' + uri, async () => { const t = (memo.has(`get ${uri} 0 100`) ? await raw(uri) : await raw(uri, 0, 1))?.tracks?.[0]; if (!/^spotify:track:/.test(t?.uri || '')) return null; await look([t.uri]); return toTrack(t); }, 600000);
  // een knop voor een ander apparaat: alleen als Spotify zegt dat het daar speelt, anders doen we niets
  async function elders(path, d, id) {
    if (!has || !id) return null; const p = path.split('?')[0].slice(10), uit = (j) => (j ? new Response(null, { status: 204 }) : null);
    if (p === '/play' && (d?.uris || d?.context_uri)) { const i = d.offset?.position || 0, uri = d.offset?.uri || (d.uris ? d.uris[i] : i ? null : (await first(d.context_uri))?.uri || d.context_uri); return /^spotify:\w+:\w+$/.test(uri || '') ? uit(await ask('play', uri, '--device', id)) : null; }
    const w = { '/play': 'resume', '/pause': 'pause', '/next': 'next', '/previous': 'previous' }[p]; if (!w) return null;
    return (await ask('devices', 'list'))?.devices?.some((x) => x.is_active && x.device_id === id) ? uit(await ask(w)) : null;
  }
  const CLI = window.CLI = { has: true, first, run, queue, now, look, elders };
  ask('status').then((j) => { CLI.staat = j; });
})();
