/* Afterglow lokaal: bedient de Spotify-app op deze pc rechtstreeks via Windows. Zo speelt alles door, ook als
   Spotify's server Afterglow even niet toelaat, en hoeft er niet steeds gevraagd te worden wat er speelt. */
'use strict';
(() => {
  const host = window.chrome?.webview; if (!host?.addEventListener || !window.LIB) return;
  const { X } = AG, { get, soft } = LIB;
  const norm = (s) => String(s || '').toLowerCase().normalize('NFKD').replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
  const keyOf = (title, artist) => norm(title) + '|' + norm(String(artist || '').split(',')[0]);
  const known = new Map(), learn = (t) => { if (!t?.uri || !t.name || !/^(spotify:track|afterglow):/.test(t.uri)) return; const k = keyOf(t.name, t.artists?.[0]?.name); if (/^s/.test(t.uri) || !/^s/.test(known.get(k)?.uri || '')) known.set(k, t); known.set(t.uri, t); };
  const big = (t) => ({ at: t.at, id: t.i, uri: t.u, name: t.n, duration_ms: t.d, artists: t.a, track_number: t.k, album: { id: t.al.i, uri: t.al.u, name: t.al.n, artists: (t.a || []).slice(0, 1), release_date: String(t.al.y || ''), total_tracks: t.al.tt, images: t.al.m ? [{ url: t.al.m, width: 300 }] : [] } });
  const pool = () => (store.get('pool')?.l || []).map(big); pool().forEach(learn);

  let L = { on: false }, art = '', artKey = '', n = 0, Q = null, timer = 0, openedAt = 0, mine = false, asked = '', lastLocal = 0, busy = null;
  const wait = new Map();
  let skipAt = -1e4; const cmd = (a, v, ms = 4000) => new Promise((ok) => { const id = ++n; if (a === 'next' || a === 'prev') skipAt = performance.now(); wait.set(id, ok); host.postMessage({ t: 'sp', a, v, id }); setTimeout(() => { if (wait.delete(id)) ok(false); }, ms); });
  const blocked = () => Date.now() < backoffUntil;

  /* ---------- volledige tracklijst van een plaat waarvan we alleen je hartjes kennen, via Deezer ---------- */
  const base = (s) => norm(String(s || '').replace(/\s+-\s+.*$/, '').replace(/\s*[([].*$/, '')) || norm(s), albums = new Map();
  const dz = (p) => fetch('/dz/' + p).then((r) => (r.ok ? r.json() : null)).catch(() => null);
  function fullAlbum(hearts) {
    const al = hearts[0].album, by = hearts[0].artists.slice(0, 1); if (albums.has(al.id)) return albums.get(al.id);
    const p = (async () => {
      const found = (await dz('search/album?limit=25&q=' + encodeURIComponent(`${by[0].name} ${al.name.replace(/\s*[([].*$/, '')}`)))?.data || [];
      const c = found.filter((x) => x.nb_tracks === al.total_tracks && norm(x.artist?.name) === norm(by[0].name) && base(x.title) === base(al.name))[0]; if (!c) return null;
      const l = (await dz(`album/${c.id}/tracks?limit=100`))?.data || []; if (l.length !== al.total_tracks) return null;
      const items = l.map((t, i) => ({ id: `lokaal-${al.id}-${i + 1}`, uri: `afterglow:${al.id}:${i + 1}`, type: 'track', name: t.title, duration_ms: t.duration * 1000, track_number: i + 1, artists: by, album: al }));
      let hit = 0; hearts.forEach((h) => { const i = items.findIndex((t, k) => base(t.name) === base(h.name) && (k + 1 === h.track_number || !items.slice(k + 1).some((x) => base(x.name) === base(h.name)))); if (i >= 0) { items[i] = { ...h, album: al, track_number: i + 1 }; hit++; } });
      return hit < Math.ceil(hearts.length / 2) ? null : { ...al, album_type: 'album', type: 'album', artists: by, copyrights: [], tracks: { items, total: items.length } };
    })(); albums.set(al.id, p); p.then((x) => { if (!x) albums.delete(al.id); }); return p;
  }

  /* ---------- een nummer starten, en zelf doorschakelen bij een mix of playlist ---------- */
  // stil tijdens het wisselen of spoelen; het laatste dat stil wilde, zet het geluid weer aan
  let loud = -1, hush = 0;
  const quiet = async () => { const me = ++hush; if (loud < 0) { loud = L.vol >= 0 ? L.vol : X.volume || 60; store.set('stil', loud); } await cmd('vol', 0); return async () => { if (me !== hush) return; const v = loud; loud = -1; L.vol = v; await cmd('vol', v); store.set('stil', null); }; };
  async function open(uri, ms = 0) { // begint een nummer halverwege, dan hoor je het begin niet eerst
    if (snel()) { const back = ms > 3000 ? await quiet() : null; let r; try { r = await open2(uri, ms); } finally { if (back) await back(); } if (r) return r; } // lukt het zo niet, dan op de oude manier
    const al = known.get(uri)?.album; if (!L.on || (ms <= 3000 && !(al && (stray.has(al.id) || norm(al.name) === norm(L.album))))) return open1(uri, ms); const back = await quiet(); try { return await open1(uri, ms); } finally { await back(); }
  }
  /* Via Spotify's eigen bediening: binnen een tel, en meteen bij het goede nummer. */
  let uit = 0, opent = 0, rij = Promise.resolve(); const snel = () => !!window.CLI?.has && Date.now() > uit;
  async function open2(uri, ms = 0) {
    const me = ++turn, from = keyOf(L.title, L.artist), t = known.get(uri), want = t && keyOf(t.name, t.artists?.[0]?.name); openedAt = Date.now(); mine = true; clearTimeout(timer);
    L.pos = ms; L.at = performance.now(); if (t) { S.progress = ms; S.at = performance.now(); } busy = want || null; if (L.shuffle && /:track:/.test(uri)) cmd('shuffle', false);
    try {
      // een voor een: anders kan een oudere klik later aankomen dan de nieuwste
      const vorig = rij; let klaar; rij = new Promise((r) => { klaar = r; }); let ok; try { await vorig; if (me !== turn) return 'weg'; ok = await cmd('start', uri, 16000); } finally { klaar(); }
      if (me !== turn) return 'weg'; if (!ok) { uit = Date.now() + 20000; return false; }
      const end = performance.now() + (L.on ? 4000 : 9000); while (performance.now() < end) {
        const k = keyOf(L.title, L.artist); if (L.on && L.playing && (!want ? k !== from || performance.now() > end - 2800 : k === want || near(k, want) || (k !== from && performance.now() > end - 2000))) { openedAt = Date.now(); if (ms > 3000) { await cmd('seek', Math.round(ms)); await sleep(180); } return true; }
        await sleep(70); if (me !== turn) return 'weg';
      }
      return true; // Spotify nam de opdracht aan; niet nog eens starten, dan begint het nummer opnieuw
    } finally { if (me === turn) { busy = null; if (L.on) show(); } }
  }
  // Spotify doet er 1,5 tot 3 tellen over om een nummer te openen, en wisselt alleen als het op dat moment stilstaat. Te vroeg opnieuw proberen
  // zet het nummer dat net wil beginnen weer stil. Dus: wachten, en pas herhalen als het oude nummer weer doorloopt of er lang niets gebeurt.
  // Was je eerder halverwege een plaat, dan gaat Spotify daar soms verder in plaats van bij het gevraagde nummer (stray). Dan stappen we stil naar het goede.
  let turn = 0; const stray = new Set(), asks = [], near = (a, b) => { const [t, x] = a.split('|'), [u, y] = b.split('|'); return x === y && !!t && !!u && (t.startsWith(u) || u.startsWith(t)); };
  const spot = (l, name, dur) => { const c = l.map((t, i) => ({ i, n: norm(t.name) === norm(name) ? 0 : base(t.name) === base(name) ? 1 : 9, d: dur && t.duration_ms ? Math.abs(t.duration_ms - dur) : 0 })).filter((x) => x.n < 9).sort((a, b) => a.n - b.n || a.d - b.d)[0]; return c ? c.i : -1; };
  async function reach(l, i) { // van het nummer waar Spotify nu is naar nummer i van dezelfde plaat, stap voor stap op de titel af
    const me = turn, at = () => spot(l, L.title, L.dur); if (!L.shuffle && performance.now() - skipAt > 900 && at() === i) return true; busy = '#'; const back = await quiet(); let miss = 0, nu = -1;
    try {
      if (L.shuffle) { await cmd('shuffle', false); await sleep(250); }
      while (me === turn && performance.now() - skipAt < 900) { cmd('look'); await sleep(150); } // een eerdere stap is misschien nog niet te zien
      while (me === turn && miss < 4) {
        nu = at(); if (nu < 0 || nu === i) break; const next = nu + (nu < i ? 1 : -1);
        if (next < nu) await cmd('seek', 0); if (me !== turn) break; if (!await cmd(next > nu ? 'next' : 'prev')) { miss++; await sleep(200); continue; }
        for (let w = 0; w < 14 && me === turn && at() === nu; w++) { await sleep(110); if (w % 3 === 2 && at() === nu) cmd('look'); }
        if (at() === nu) miss++; else if (at() === next) miss = 0;
      }
      if (me === turn && nu === i) await cmd('seek', 0);
    } finally { await back(); if (me === turn) { busy = null; openedAt = Date.now(); if (L.on) show(); } }
    return me !== turn || nu === i;
  }
  async function blind(t) { // volgorde onbekend: eerst naar het begin van de plaat, dan vooruit tot het goede nummer
    const me = turn, ok = () => near(keyOf(L.title, L.artist), keyOf(t.name, t.artists?.[0]?.name)), max = t.album.total_tracks || 30; await hopBy(-60, 2);
    if (me === turn && t.track_number > 1 && !ok()) await hopBy(t.track_number - 1); for (let n = t.track_number || 1; n < max && me === turn && !ok(); n++) await hopBy(1, 1);
    return me !== turn || ok();
  }
  async function open1(uri, ms) { // geeft true (het loopt), false (niet gelukt) of 'weg' (er is intussen iets anders gekozen)
    const me = ++turn, from = keyOf(L.title, L.artist); let sent = 0, tries = 0, last = '', since = 0, nudged = 0;
    openedAt = Date.now(); mine = true; clearTimeout(timer);
    const cold = !L.on, t = known.get(uri), want = t && keyOf(t.name, t.artists?.[0]?.name), mark = want || null;
    if (t) { S.progress = ms; S.at = performance.now(); }
    if (want) { asks.unshift(want); asks.length = Math.min(asks.length, 4); }
    const go2 = async () => { tries++; if (L.on && L.playing) { await cmd('pause'); await sleep(60); } if (me !== turn) return true; const ok = await cmd('open', uri); sent = performance.now(); last = ''; return ok; };
    busy = mark; if (!await go2()) { if (me === turn) busy = null; return false; }
    if (cold) toast('Spotify wordt gestart…', 4000);
    const end = performance.now() + (cold ? 25000 : 16000);
    try { while (performance.now() < end) {
      await sleep(120); if (me !== turn) return 'weg'; const now = performance.now(); if (!L.on) { sent = now; continue; }
      const gone = now - sent, k = keyOf(L.title, L.artist), state = L.playing + k; if (state !== last) { last = state; since = now; } const steady = now - since;
      const here = want ? (k === want ? k !== from || gone > 700 : k !== from && (near(k, want) || (steady > 1500 && !asks.includes(k)))) : gone > 700; // Spotify schrijft een titel soms net anders
      if (here && L.playing) { openedAt = Date.now(); if (ms > 3000) { await cmd('seek', Math.round(ms)); await sleep(220); } return true; }
      if (!here && t?.album?.id && L.playing && gone > 700 && steady > 800 && norm(L.album) === norm(t.album.name)) { // wel de plaat, niet het nummer
        stray.add(t.album.id); const l = await listOf('spotify:album:' + t.album.id), i = l.findIndex((x) => x.uri === uri), j = i < 0 ? spot(l, t.name, t.duration_ms) : i;
        if (me !== turn) return 'weg'; if ((j >= 0 && await reach(l, j)) || (me === turn && await blind(t))) { if (me !== turn) return 'weg'; if (ms > 3000) { await cmd('seek', Math.round(ms)); await sleep(220); } return true; } busy = mark; last = '';
      }
      if (here) { if (steady > (k === from ? 4000 : 1200) && now - nudged > 1200) { nudged = now; cmd('play'); } } else if (tries < 4 && (gone > 5000 || (L.playing && gone > 700 && steady > 1500))) await go2();
    } } finally { if (me === turn) busy = null; }
    if (L.on) show(); toast('Spotify reageert even niet. Probeer het nog eens.', 5000); return false;
  }
  const naarBegin = async () => { const ok = await cmd('seek', 0); if (ok) { L.pos = 0; L.at = performance.now(); } return ok; }; // meteen onthouden, dan gaat een tweede klik echt terug
  const step = async (d) => { if (!Q || !Q.uris[Q.i + d]) return false; Q.i += d; await open(Q.uris[Q.i]); return true; };
  function plan() { // vlak voor het einde het volgende nummer klaarzetten
    clearTimeout(timer); if (!Q || !L.playing || L.repeat === 'track' || !L.dur) return;
    const left = L.dur - (L.pos + performance.now() - L.at); if (left < 60000) timer = setTimeout(async () => { if (Q && L.playing && !await step(1) && !Q.uris[Q.i + 1]) Q = null; }, Math.max(0, left - (snel() ? 700 : 450)));
  }
  const listOf = async (ctx) => {
    const [, kind, id] = ctx.split(':'); if (/^spotify:user:\w+:collection$/.test(ctx)) return pool(); // je hartjes
    if (kind === 'artist') return pool().filter((t) => t.artists.some((a) => a.id === id));
    if (kind === 'album') { const a = await soft(get('/albums/' + id)); return (a?.tracks?.items || []).map((t) => ({ ...t, album: a })); }
    if (kind === 'playlist') { const p = await soft(get('/playlists/' + id)), pick = (x) => x?.item || x?.track; return (p?.items?.items || p?.tracks?.items || []).map(pick).filter((t) => t?.uri && t.type !== 'episode'); }
    return [];
  };
  // Stil een paar nummers terug of vooruit op de plaat, bijvoorbeeld naar kant A, nummer 1. Elke stap telt pas als Spotify echt van nummer wisselde:
  // 'vorige' begint namelijk hetzelfde nummer opnieuw als het al een paar tellen loopt.
  async function hopBy(n, give = 3) {
    const me = turn, steps = Math.abs(n); if (steps < 1 || steps > 60) return; busy = '#'; const back = await quiet(); let done = 0, miss = 0;
    try {
      while (me === turn && done < steps && miss < give) {
        const was = L.title; if (n < 0) await cmd('seek', 0); if (!await cmd(n < 0 ? 'prev' : 'next')) { miss++; await sleep(200); continue; }
        for (let w = 0; w < 14 && L.title === was; w++) { await sleep(110); if (w % 3 === 2 && L.title === was) cmd('look'); }
        if (L.title === was) miss++; else { done++; miss = 0; }
      }
    } finally { if (me === turn) await cmd('seek', 0); await back(); if (me === turn) busy = null; openedAt = Date.now(); if (L.on) show(); }
  }
  async function play2(d) { // platen, playlists en artiesten speelt Spotify zelf door; alleen een losse mix schakelen wij
    const los = !d.context_uri && /^afterglow:(\w+):\d+$/.exec(d.uris?.[d.offset?.position || 0]); if (los) d = { ...d, uris: undefined, context_uri: 'spotify:album:' + los[1], offset: { uri: d.uris[d.offset?.position || 0] } };
    const ctx = d.context_uri || null, album = /^spotify:album:/.test(ctx || ''), eigen = /:collection$/.test(ctx || ''), mix = !!window.LOKAAL.mix, nr = /^afterglow:\w+:(\d+)$/.exec(d.offset?.uri || ''), pos = nr ? +nr[1] - 1 : d.offset?.position || 0, off = nr ? null : d.offset?.uri, ms = d.position_ms || 0;
    const start = async (uri) => { X.ctx = ctx; Q = null; const r = await open(uri, ms); if (r === true) X.ctx = ctx; return !!r; };
    if (ctx && !eigen && (mix || (!off && !pos))) { // van voren af aan, of door elkaar
      if (L.on && !!L.shuffle !== mix) await cmd('shuffle', mix);
      // Ligt een plaat er al op, dan gaat Spotify verder waar je was. Daarom wijzen we zelf het eerste nummer aan.
      const f = mix || !/:(album|playlist):/.test(ctx) ? null : await CLI.first(ctx); if (f) learn(f); if (f && album) { let r = await start(f.uri); if (r && L.shuffle) cmd('shuffle', false); return r; }
      let r = await start(ctx); if (f && r && !L.shuffle && Q === null) { const nu = keyOf(L.title, L.artist); if (!near(nu, keyOf(f.name, f.artists?.[0]?.name)) && await start(f.uri)) r = await start(ctx); } if (mix && r && !L.shuffle) cmd('shuffle', true);
      if (!mix && album && r && L.shuffle) { await cmd('shuffle', false); r = await start(ctx); } return r; // shuffle bleek nog aan: opnieuw, nu vanaf nummer 1
    }
    if (album && off) return start(off); // een nummer van een plaat: Spotify gaat daarna vanzelf door met die plaat
    let uris = d.uris || []; if (ctx) { const l = await listOf(ctx); l.forEach(learn); uris = l.map((t) => t.uri); }
    if (album) return uris[pos] ? start(uris[pos]) : false;
    let at = off ? uris.indexOf(off) : pos; if (at < 0) { uris = [off, ...uris]; at = 0; } const want = uris[at]; uris = uris.filter((u) => /^spotify:(track|episode):/.test(u)); at = Math.max(0, uris.indexOf(want)); if (!uris.length) return false;
    if (mix && ctx) { for (let i = uris.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [uris[i], uris[j]] = [uris[j], uris[i]]; } at = 0; }
    X.ctx = ctx; Q = { uris, i: at }; return !!await open(uris[at], ms);
  }
  async function play(d) {
    if (d && snel()) { opent++; try { const r = await play2(d); if (r) return r; } finally { opent--; } }
    if (!d) { if (L.on) return cmd('play'); return false; }
    const los = !d.context_uri && /^afterglow:(\w+):\d+$/.exec(d.uris?.[d.offset?.position || 0]); if (los) d = { ...d, uris: undefined, context_uri: 'spotify:album:' + los[1], offset: { uri: d.uris[d.offset?.position || 0] } }; // alleen via zijn plaat te vinden
    let uris = d.uris || [], at = d.offset?.position || 0, auto = false, hop = 0, whole = null, goal = 0, los1 = false; const ctx = d.context_uri || null;
    if (ctx) { const l = await listOf(ctx); l.forEach(learn); uris = l.map((t) => t.uri); const album = /:album:/.test(ctx);
      if (d.offset?.uri) { const nr = /^afterglow:\w+:(\d+)$/.exec(d.offset.uri); at = uris.indexOf(d.offset.uri); if (at < 0 && nr) at = Math.min(uris.length, +nr[1]) - 1; if (at < 0) { const k = known.get(d.offset.uri); at = k ? spot(l, k.name, k.duration_ms) : -1; if (at >= 0) uris[at] = d.offset.uri; else { uris = [d.offset.uri]; at = 0; los1 = true; } } }
      if (!uris.length) { await cmd('open', ctx); toast('Deze lijst kan nu niet geladen worden. Ik heb hem in Spotify geopend; druk daar op afspelen.', 6000); return true; }
      if (window.LOKAAL.mix) { for (let i = uris.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [uris[i], uris[j]] = [uris[j], uris[i]]; } at = 0; } else auto = album; // een plaat loopt in Spotify vanzelf door
      if (auto && !los1 && l.length > 1 && l.length >= (l[0].album?.total_tracks || 1e9)) { whole = l; goal = at; }
      if (auto && !/^spotify:/.test(uris[at])) { // dit nummer heeft geen link: begin bij het dichtstbijzijnde dat we wel kennen en spoel door
        const k = uris.map((u, i) => (/^spotify:track:/.test(u) ? i : -1)).filter((i) => i >= 0).sort((a, b) => Math.abs(a - at) - Math.abs(b - at))[0]; if (k == null) { await cmd('open', ctx); return true; } hop = at - k; at = k;
      } else if (auto && !d.offset?.uri && at === 0 && l.length < (l[0]?.album?.total_tracks || 0)) hop = 1 - (l[0].track_number || 1);
    }
    if (!auto) { const want = uris[at]; uris = uris.filter((u) => /^spotify:(track|episode):/.test(u)); at = Math.max(0, uris.indexOf(want)); } if (!uris[at]) return false;
    const same = whole && L.on && L.playing && X.ctx === ctx && spot(whole, L.title, L.dur) >= 0 && norm(L.album) === norm(whole[0].album.name); X.ctx = ctx; Q = auto ? null : { uris, i: at };
    if (same && !d.position_ms) { turn++; openedAt = Date.now(); clearTimeout(timer); if (spot(whole, L.title, L.dur) === goal) { await cmd('seek', 0); return true; } if (await reach(whole, goal)) return true; } // deze plaat ligt er al op
    const ok = await open(uris[at], d.position_ms || 0);
    if (ok === true && auto) { cmd('shuffle', false); if (!whole || !await reach(whole, goal)) await hopBy(hop); }
    return !!ok;
  }

  /* wat komt hierna? */
  async function upNext() {
    if (!Q && snel()) { const j = await soft(CLI.queue()); if (j) { j.queue.forEach(learn); return j.queue; } }
    if (Q) return Q.uris.slice(Q.i + 1, Q.i + 31).map((u) => known.get(u)).filter(Boolean);
    const it = item(), ctx = X.ctx || (blocked() && it.album?.id ? 'spotify:album:' + it.album.id : null); if (!/:album:/.test(ctx || '')) return blocked() ? [] : null;
    const l = await listOf(ctx), i = l.findIndex((t) => t.id === it.id || base(t.name) === base(it.name)); return i < 0 ? (blocked() ? [] : null) : l.slice(i + 1);
  }

  /* ---------- opdrachten die anders naar Spotify's server gaan ---------- */
  const active = () => L.on && (L.playing || (mine && Date.now() - lastLocal < 600000));
  async function run(method, path, data, force) {
    if (method === 'GET') { if (path !== '/me/player/queue' || !active()) return null; const l = await upNext(); return l ? new Response(JSON.stringify({ queue: l }), { status: 200 }) : null; }
    if (!path.startsWith('/me/player')) return null; if (window.DOEL?.elders && !L.playing) return null; /* het speelt op een speaker of telefoon */ if (/afterglow:/.test(JSON.stringify(data || ''))) force = true; const u = new URL('https://x' + path), p = u.pathname.slice(10), q = u.searchParams, use = force || blocked();
    const done = (ok) => new Response(null, { status: ok ? 204 : 404 });
    if (p === '/play' && data && (data.uris || data.context_uri)) return use ? done(await play(data)) : (mine = false, Q = null, null);
    if (!L.on || !(use || active())) return null;
    if (p === '/queue' && Q && /^spotify:track:/.test(q.get('uri') || '') && (known.has(q.get('uri')) || snel())) { const u = q.get('uri'); if (!known.has(u)) CLI.look([u]); Q.uris.splice(Q.i + 1, 0, q.get('uri')); return done(true); }
    if (p === '/play') { mine = true; return done(await cmd('play')); }
    if (p === '/pause') { mine = true; return done(await cmd('pause')); }
    if (/^\/(next|previous)$/.test(p)) for (let i = 0; i < 50 && (busy || opent) && !Q; i++) await sleep(60); // eerst het gekozen nummer laten beginnen
    if (p === '/next') return done(await step(1) || await cmd('next'));
    if (p === '/previous') return done((L.pos + (L.playing ? performance.now() - L.at : 0) > 4000 || (Q && !Q.i) ? await naarBegin() : await step(-1)) || await cmd('prev'));
    if (p === '/seek') return done(await cmd('seek', +q.get('position_ms')));
    if (p === '/shuffle') return done(await cmd('shuffle', q.get('state') === 'true'));
    if (p === '/repeat') return done(await cmd('repeat', q.get('state')));
    if (p === '/volume' && loud >= 0) { loud = +q.get('volume_percent'); return done(true); }
    if (p === '/volume') return (await cmd('vol', +q.get('volume_percent'))) ? done(true) : null;
    return null;
  }

  /* ---------- wat speelt er? ---------- */
  function item() {
    const k = keyOf(L.title, L.artist), q = Q && known.get(Q.uris[Q.i]); if (q && keyOf(q.name, q.artists?.[0]?.name) === k) return q;
    const t = known.get(k); if (t && (!L.album || norm(t.album?.name) === norm(L.album))) return t;
    if (t) return { ...t, album: { ...t.album, name: L.album }, duration_ms: L.dur || t.duration_ms };
    const mate = [...known.values()].find((x) => x.album?.id && norm(x.album.name) === norm(L.album) && norm(x.artists?.[0]?.name) === k.split('|')[1]); // een ander nummer van dezelfde plaat kennen we wel
    if (mate) return { id: 'lokaal-' + k, uri: '', name: L.title, type: 'track', duration_ms: L.dur, artists: mate.artists.slice(0, 1), album: mate.album };
    return { id: 'lokaal-' + k, uri: '', name: L.title, type: 'track', duration_ms: L.dur, artists: String(L.artist).split(', ').map((name) => ({ name })), album: { name: L.album, images: art && artKey === k ? [{ url: art, width: 300 }] : [] } };
  }
  function show() {
    const it = item(); it.type ??= 'track'; const was = X.ctx, dev = { id: window.AFTERGLOW_DEVICE || 'lokaal', name: 'Deze pc', volume_percent: loud >= 0 ? loud : L.vol >= 0 ? L.vol : X.volume, supports_volume: true };
    const j = { is_playing: L.playing, progress_ms: L.pos, item: it, device: dev, shuffle_state: L.shuffle, repeat_state: L.repeat, context: was ? { uri: was } : null };
    S.polled = true; try { window.onPlayerJSON?.(j); } catch (e) { console.warn(e); }
    applyPlayback(normalize(j), L.at);
  }
  host.addEventListener('message', (e) => {
    const m = e.data; if (m?.t === 'spdone') { const f = wait.get(m.id); wait.delete(m.id); f?.(m.ok); return; }
    if (m?.t !== 'sp') return; if (!m.on) { L = { on: false }; Q = null; clearTimeout(timer); return; }
    if (loud < 0 && store.get('stil') > 0) { const v = store.get('stil'); store.set('stil', null); if (m.vol === 0) { m.vol = v; cmd('vol', v); } } // Afterglow sloot net tijdens een stille wissel: geluid terug
    const k = keyOf(m.title, m.artist), nieuw = k !== keyOf(L.title, L.artist); if (m.art) { art = m.art; artKey = k; }
    L = { ...m, art: null, at: performance.now() }; if (m.playing) { lastLocal = Date.now(); mine = true; if (window.DOEL) DOEL.t = 0; }
    if (nieuw && Q && !busy && Date.now() - openedAt > 2500) { // zelf iets anders gekozen in Spotify? Dan volgen we dat.
      const i = Q.uris.findIndex((u) => { const t = known.get(u); return t && keyOf(t.name, t.artists?.[0]?.name) === k; }); if (i >= 0) Q.i = i; else { Q = null; X.ctx = null; }
    }
    if (busy && (busy !== k || !m.playing)) return; // nog aan het wisselen
    if (active()) show(); plan();
    if (nieuw && active() && snel() && !busy && asked !== k && (!known.has(k) || !/^spotify:track:/.test(known.get(k).uri))) { asked = k; soft(CLI.now()).then((j) => { if (j?.item && near(keyOf(j.item.name, j.item.artists?.[0]?.name), keyOf(L.title, L.artist))) { known.set(keyOf(L.title, L.artist), j.item); learn(j.item); if (L.on && active()) show(); } }); }
    else if (nieuw && active() && !snel() && !known.has(k) && !blocked() && asked !== k) { asked = k; soft(api('GET', '/me/player').then((r) => (r.status === 200 ? r.json() : null))).then((j) => { if (j?.item) { learn(j.item); X.ctx = j.context?.uri || null; if (L.on && active()) show(); } }); }
  });
  const adopt = () => { if (!L.on || !L.title || S.track) return false; mine = true; lastLocal = Date.now(); show(); return true; };
  const laat = () => { mine = false; lastLocal = 0; Q = null; clearTimeout(timer); };
  window.LOKAAL = { run, laat, adopt, cmd, fullAlbum, big, active, learn, pool, get state() { return { ...L, queue: Q && Q.uris.length, i: Q?.i }; } };
  host.postMessage({ t: 'splook' });
})();
