'use strict';
const $ = s => document.querySelector(s);
const native = !!window.__TAURI__?.core?.invoke;
const call = (name, args = {}) => window.__TAURI__.core.invoke(name, args);
const esc = v => String(v ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const shape = {
    layers: '<path d="m3 12 9 4.7 9-4.7M3 16l9 4.7 9-4.7M3 8l9-4.7L21 8l-9 4.7z"/>',
    down: '<path d="m6 9 6 6 6-6"/>', next: '<path d="m9 6 6 6-6 6"/>', back: '<path d="M19 12H5m6-6-6 6 6 6"/>',
    plus: '<path d="M12 5v14M5 12h14"/>', x: '<path d="m6 6 12 12M6 18 18 6"/>',
    search: '<circle cx="10.5" cy="10.5" r="7"/><path d="m16 16 5 5"/>',
    filter: '<path d="M3 7h4m4 0h10M3 17h10m4 0h4"/><circle cx="9" cy="7" r="2"/><circle cx="15" cy="17" r="2"/>',
    settings: '<path d="M10 2h4l.7 2.6 2.2 1.3 2.6-.7 2 3.5-1.9 1.9v2.8l1.9 1.9-2 3.5-2.6-.7-2.2 1.3L14 22h-4l-.7-2.6-2.2-1.3-2.6.7-2-3.5 1.9-1.9v-2.8L2.5 8.7l2-3.5 2.6.7 2.2-1.3z"/><circle cx="12" cy="12" r="3.3"/>',
    vps: '<rect x="3" y="3" width="18" height="7" rx="2"/><rect x="3" y="14" width="18" height="7" rx="2"/><path d="M7 6.5h.4M7 17.5h.4m4-11h5m-5 11h5"/>',
    domain: '<circle cx="12" cy="12" r="9.3"/><ellipse cx="12" cy="12" rx="4.2" ry="9.3"/><path d="M3 12h18"/>',
    cloud: '<path d="M6.5 18.5a4.5 4.5 0 0 1-.8-8.93A6.7 6.7 0 0 1 18.7 9a4.8 4.8 0 0 1-.6 9.53z"/>',
    nc: '<circle cx="12" cy="12" r="4.9"/><circle cx="3.7" cy="12" r="2.7"/><circle cx="20.3" cy="12" r="2.7"/>',
    sync: '<path d="M20 10a8.2 8.2 0 0 0-14-4L3 9m0-5v5h5M4 14a8.2 8.2 0 0 0 14 4l3-3m0 5v-5h-5"/>',
    file: '<path d="M5 4a2 2 0 0 1 2-2h7l5 5v13a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2zM14 2v6h5M9 13h6m-6 4h4"/>',
    folder: '<path d="M2 6a2 2 0 0 1 2-2h6l2 3h8a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2zM2 10h20"/>',
    calendar: '<rect x="3" y="5" width="18" height="16" rx="3"/><path d="M7 3v4m10-4v4M3 10h18M7 14h1m4 0h1m3 0h1M7 17h1m4 0h1"/>',
    arrow: '<path d="M6 18 18 6M7 6h11v11"/>', check: '<path d="m4 13 5 5L20 6"/>',
    download: '<path d="M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4"/>',
    upload: '<path d="M12 15V3m-5 5 5-5 5 5M4 16v4h16v-4"/>',
    lock: '<rect x="5" y="10" width="14" height="11" rx="3"/><path d="M8 10V7a4 4 0 0 1 8 0v3m-4 4v3"/>',
    pulse: '<path d="M2 12h5l3-8 4 16 3-8h5"/>'
};
const ic = (key, n = 18) => `<svg width="${n}" height="${n}" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.72" stroke-linejoin="round" stroke-linecap="round">${shape[key]}</svg>`;
const btn = (act, txt, cls = '', attr = '') => `<button type="button" class="${cls}" data-act="${esc(act)}" ${attr}>${txt}</button>`;
const round = (a, i, label) => btn(a, ic(i, 18), 'round', `aria-label="${label}" title="${label}"`);
const pick = (a, i, t, desc) => btn(a, ic(i, 21) + `<span><b>${t}</b><small>${desc}</small></span>` + ic('next', 16), 'pick');
const tag = (str, tone = '') => `<span class="tag ${tone}">${str}</span>`;
const sym = t => `<span class="symbol ${t}">${ic(t, 19)}</span>`;
const mark = (tone = '') => `<i class="dot ${tone}"></i>`;
const textPair = (name, sub) => `<div><strong>${esc(name)}</strong><small>${esc(sub)}</small></div>`;
const pair = (t, v) => `<div class="between"><span>${t}</span><strong>${esc(v)}</strong></div>`;
const day = 86400000, types = { vps: 'Serveur VPS', domain: 'Domaine', cloud: 'Nextcloud' }, modes = { manual: 'Manuel', auto: 'Automatique', unknown: 'À vérifier' };
const pad = n => String(n).padStart(2, '0');
function iso(d = new Date()) { return d.getFullYear() + '-' + pad(d.getMonth() + 1) + '-' + pad(d.getDate()); }
const offset = n => new Date(Date.parse(iso()) + n * day).toISOString().slice(0, 10);
const days = s => s ? Math.round((Date.parse(s) - Date.parse(iso())) / day) : Infinity;
const date = (s, opts = { day: 'numeric', month: 'short', year: 'numeric' }) => s ? new Date(s + 'T12:00:00').toLocaleDateString('fr-FR', opts) : 'À préciser';
const stamp = t => t ? new Date(t).toLocaleString('fr-FR', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }) : 'Date inconnue';
const age = t => !t ? 'Date inconnue' : Date.now() < t ? 'Date future' : Date.now() - t < 60000 ? 'À l’instant' : Date.now() - t < 3600000 ? 'Il y a ' + Math.floor((Date.now() - t) / 60000) + ' min' : Date.now() - t < day ? 'Il y a ' + Math.floor((Date.now() - t) / 3600000) + ' h' : new Date(t).toLocaleDateString('fr-FR', { day: 'numeric', month: 'short' });
const bytes = n => { if (n == null)
    return 'Inconnu'; let i = 0; while (n >= 1000 && i < 4) {
    i++;
    n /= 1000;
} return n.toLocaleString('fr-FR', { maximumFractionDigits: 1 }) + ' ' + ['o', 'Ko', 'Mo', 'Go', 'To'][i]; };
function dueLabel(d) { return !Number.isFinite(d) ? 'Sans date' : d < 0 ? 'Dépassée' : d === 0 ? 'Aujourd’hui' : d === 1 ? 'Demain' : d + ' jours'; }
const tone = d => !Number.isFinite(d) ? '' : d <= 7 ? 'red' : d <= 30 ? 'gold' : 'ok';
function sample() {
    const list = [
        ['vps', 'VPS Production', 4, 'manual', 'VPS KVM', '192.0.2.10'],
        ['domain', 'atelier.example', 12, 'auto', 'Nom de domaine'],
        ['cloud', 'Nextcloud', 23, 'manual', 'Stockage cloud'],
        ['vps', 'VPS Applications', 49, 'auto', 'VPS KVM', '192.0.2.11'],
        ['domain', 'boutique.example', 76, 'manual', 'Nom de domaine'],
        ['domain', 'portail.example', 97, 'auto', 'Domaine et hébergement'],
        ['vps', 'VPS Développement', 143, 'manual', 'VPS KVM', '192.0.2.12']
    ];
    return list.map(([type, name, n, mode, plan, host], i) => ({ id: 'sample' + i, type, name, plan, mode, date: offset(n), host: host || '', user: host ? 'suivi' : '', port: 22, source: 'demo' }));
}
const fakeCloud = () => ({ used: 314200000000, free: 185800000000, entries: [
        { name: 'production-db.sql.gz', size: 842000000, modified: Date.now() - 42 * 60000 },
        { name: 'applications.tar.gz', size: 6500000000, modified: Date.now() - 3.6e6 * 3 },
        { name: 'developpement.zip', size: 2300000000, modified: Date.now() - 3.6e6 * 5 },
        { name: 'Archives', folder: true, modified: Date.now() - day * 4 }
    ] });
// Les secrets de session ne font jamais partie des objets enregistrés.
// Conserver la clé de stockage et les UID iCalendar des registres existants.
const storeKey = 'ci.abonnements.v1';
const fresh = () => ({ type: 'all', when: 'all', order: 'date' });
let records = [], demo = false, hardError = '', statusText = '', filters = fresh(), stats = {}, cloud = null, dir = [], lastCloud = 0, lws = false, lastLws = 0, cloudError = '', lwsError = '', run = false, session = 0, busy = false, toastTimer;
const uid = () => crypto.randomUUID();
const active = () => records.filter(r => r.type === 'vps');
const validDate = s => /^\d{4}-\d\d-\d\d$/.test(s) && s.slice(0, 4) >= '1900' && Number.isFinite(Date.parse(s)) && new Date(s).toISOString().slice(0, 10) === s;
const hostOk = s => /^(?!-)[a-z0-9._-]{1,253}$/i.test(s) || /^[a-f0-9:]+$/i.test(s) && s.includes(':');
function verify(row) {
    if (!row || !Object.hasOwn(types, row.type) || !Object.hasOwn(modes, row.mode))
        throw Error('Type ou mode inconnu.');
    for (let [v, l] of [[row.name, 90], [row.plan, 100], [row.user, 64], [row.host, 253], [row.date, 10]])
        if (typeof v !== 'string' || v.length > l || /[\x00-\x1f]/.test(v))
            throw Error('Champ absent ou invalide.');
    if (!row.name.trim() || row.date && !validDate(row.date))
        throw Error('Vérifiez le nom et la date.');
    if (row.host || row.user) {
        if (row.type !== 'vps' || !hostOk(row.host) || !/^(?!-)[a-z0-9._-]{1,64}$/i.test(row.user) || !Number.isInteger(row.port) || row.port < 1 || row.port > 65535)
            throw Error('Indiquez un hôte, un utilisateur et un port SSH valides, ou laissez ces deux champs vides.');
    }
    return { id: uid(), name: row.name.trim(), type: row.type, plan: row.plan.trim(), date: row.date, mode: row.mode, host: row.host, user: row.user, port: row.host ? row.port : 22, source: 'manual' };
}
function decode(list, local = false) {
    if (!Array.isArray(list) || list.length > 5000)
        throw Error('Liste invalide ou trop longue.');
    const ids = new Set();
    return list.map(r => {
        let v = verify(r);
        if (local) {
            if (!/^[a-f0-9-]{36}$/.test(r.id) || ids.has(r.id))
                throw Error('Référence invalide.');
            ids.add(r.id);
            v.id = r.id;
            if (r.type === 'domain' && r.source === 'lws') {
                v.source = 'lws';
                v.synced = Number(r.synced) || 0;
                v.missing = !!r.missing;
            }
        }
        return v;
    });
}
function start(useDemo) {
    session++;
    demo = useDemo;
    filters = fresh();
    $('#q').value = '';
    stats = {};
    cloud = null;
    dir = [];
    lws = false;
    lastLws = 0;
    lastCloud = 0;
    run = false;
    cloudError = lwsError = hardError = statusText = '';
    records = [];
    if (demo) {
        records = sample();
        active().forEach((r, i) => stats[r.id] = { ram: [42, 67, 24][i], disk: [61, 52, 18][i], uptime: [1902000, 844000, 429500][i], load: [0.37, 0.56, 0.11][i], time: Date.now() });
        cloud = fakeCloud();
        lastCloud = Date.now();
    }
    else {
        try {
            records = decode(JSON.parse(localStorage.getItem(storeKey) || '[]'), true);
            localStorage.setItem(storeKey + '.started', '1');
        }
        catch {
            hardError = 'Stockage local inaccessible ou fichier endommagé. Les écritures sont désactivées pour protéger vos données.';
        }
    }
    render();
}
function commit(next) {
    if (!demo) {
        if (hardError)
            throw Error(hardError);
        try {
            localStorage.setItem(storeKey, JSON.stringify(next));
        }
        catch {
            throw Error('Enregistrement local impossible. Vérifiez les autorisations ou l’espace disponible.');
        }
    }
    records = next;
}
function toast(txt) { clearTimeout(toastTimer); $('#toast').textContent = txt; $('#toast').className = 'show'; toastTimer = setTimeout(() => $('#toast').className = '', 3400); }
function displayError(e) { const t = String(e?.message || e); if ($('#modal').open && $('#problem'))
    $('#problem').textContent = t;
else
    toast(t); }
const dialog = $('#modal');
function show(title, html, wide = false) {
    dialog.className = wide ? 'wide' : '';
    $('#inside').innerHTML = `<div class="rowhead"><h2 id="dialogTitle">${esc(title)}</h2>${round('close', 'x', 'Fermer')}</div><div class="fields">${html}<div id="problem" class="problem" role="alert"></div></div>`;
    if (!dialog.open)
        dialog.showModal();
    dialog.scrollTop = 0;
    const f = dialog.querySelector('input:not([type=file],[type=hidden]),select');
    if (f)
        f.focus();
}
function close() { dialog.close(); $('#inside').replaceChildren(); }
function resetFilters() { filters = fresh(); $('#q').value = ''; drawRows(); }
// Premier lancement. Les exemples restent isolés du stockage local.
function welcome() {
    const choice = (act, icon, title, text) => btn(act,
        '<span class="lead">' + ic(icon, 25) + '</span><span><b>' + title +
        '</b><small>' + text + '</small></span>' + ic('next', 17), 'choice');
    const options = [
        choice('new:vps', 'vps', 'Serveur VPS', 'Échéance du serveur et accès SSH'),
        choice('new:domain', 'domain', 'Nom de domaine', 'Date d’expiration et renouvellement'),
        choice('new:cloud', 'nc', 'Nextcloud', 'Abonnement au stockage de sauvegarde')
    ].join('');
    const importApi = native ? choice('connect:lws','sync','Depuis LWS','Récupérer les domaines et les hébergements') : '';
    const loadJson = choice('import','folder','Ouvrir un registre','Importer un fichier JSON enregistré sur cet appareil');
    $('#onboard').innerHTML = '<h2>Ajouter un abonnement</h2><div class="glass group">' + options +
        '</div><h2>Importer</h2><div class="glass group">' + importApi + loadJson + '</div>';
}
function isStarting() {
    return !demo && !records.length && !cloud && !lws;
}
function render() {
    const empty = isStarting();
    $('main').classList.toggle('starting',empty);
    $('.layout').hidden = empty;
    $('#onboard').hidden = !empty;
    if (empty) welcome();
    else $('#onboard').replaceChildren();
    $('#today').textContent = empty ? 'Serveurs, domaines et sauvegardes LWS' :
        demo ? 'Exemple local · Données fictives' :
        new Date().toLocaleDateString('fr-FR', {weekday:'long',day:'numeric',month:'long',year:'numeric'});
    $('#actions').innerHTML =
        (demo ? btn('switch',ic('back',16)+'Mes données','plain') : '') +
        round('settings','settings','Réglages et connexions') +
        (empty ? '' : btn('new',ic('plus',17)+'Ajouter','primary'));
    const warning = [hardError,lwsError,cloudError,
        records.some(r=>r.missing) ? 'Certains hébergements sont absents du dernier relevé. Vérifiez les dates dans LWS Panel.' : ''
    ].filter(Boolean);
    $('#notice').innerHTML=warning.length ? '<div class="notice">'+warning.map(esc).join('<br>')+'</div>':'';
    drawRows();
    drawServers();
    drawCloud();
    drawFoot();
}
function drawRows() {
    const sorted = records.slice().sort((a,b)=>days(a.date)-days(b.date)||a.name.localeCompare(b.name,'fr'));
    const soon = sorted.filter(s=>days(s.date)<=30), late=soon.filter(s=>days(s.date)<0);
    const first = sorted[0];
    $('#count').textContent = '('+records.length+')';
    const title = late.length ? late.length + (late.length > 1 ? ' échéances dépassées' : ' échéance dépassée')
        : soon.length ? soon.length + (soon.length>1?' échéances':' échéance') + ' sous 30 jours'
        : first?.date ? 'Prochaine échéance' : first ? 'Dates à compléter' : 'Ajouter un abonnement';
    const desc = first?.date ? esc(first.name) + ' · ' + date(first.date)
        : first ? 'Indiquez la date figurant dans LWS Panel.' : '';
    const summary = ic('calendar',18) + '<span class="alerttext"><b>'+title+'</b><small>'+desc+'</small></span>'+ic('next',14);
    $('#summary').innerHTML = btn(!first?'new':soon.length?'soon':'detail:'+first.id,
        summary, 'summary '+(late.length?'late':soon.length?'warn':''));

    const q = $('#q').value.trim().toLowerCase();
    let rows = sorted.filter(s => [s.name, s.plan, s.host, types[s.type]].join(' ').toLowerCase().includes(q) && (filters.type === 'all' || filters.type === s.type) && (filters.when === 'all' || filters.when === 'soon' && days(s.date) <= 30 || filters.when === 'late' && days(s.date) < 0 || filters.when === 'missing' && !s.date));
    if (filters.order === 'name')
        rows.sort((a, b) => a.name.localeCompare(b.name, 'fr'));
    if (filters.order === 'reverse')
        rows.reverse();
    const filtered = filters.type !== 'all' || filters.when !== 'all' || filters.order !== 'date' || q;
    $('#filter').classList.toggle('active', !!filtered);
    $('#applied').innerHTML = filtered ? btn('reset', rows.length + ' résultat' + (rows.length > 1 ? 's' : '') + ' · Tout afficher ' + ic('x', 13), 'active') : '';
    $('#rows').innerHTML = rows.length ? `<div class="table labels"><span>Service</span><span class="renew">Renouvellement</span><span>Expiration</span><span>Délai</span><span></span></div>` + rows.map(r => {
        let d = days(r.date);
        return btn('detail:' + r.id, `<span class="stack">${sym(r.type)}${textPair(r.name, (r.missing ? 'À vérifier · ' : r.source === 'lws' ? 'LWS · ' : '') + (r.plan || types[r.type]))}</span><span class="renew">${modes[r.mode]}</span><span class="when">${date(r.date)}</span>${tag(dueLabel(d), tone(d))}${ic('next', 15)}`, 'table sub');
    }).join('') : `<div class="empty"><p>${records.length ? 'Aucun abonnement ne correspond.' : 'Les dates et rappels apparaîtront ici.'}</p>${records.length ? btn('reset', 'Effacer les filtres') : btn('settings', ic('settings', 16) + 'Connexions et import')}</div>`;
}
function meter(p) { return `<span class="meter"><i class="${p >= 85 ? 'warn' : ''}" style="width:${Math.min(100, Math.max(0, p))}%"></i></span>`; }
function stateOf(m) { return !m ? '' : m.error ? 'red' : !demo && Date.now() - m.time > 150000 ? 'gold' : 'ok'; }
function drawServers() {
    const list = active(), on = list.filter(r => stateOf(stats[r.id]) === 'ok').length;
    const checked = list.some(r => stats[r.id]);
    const info = checked ? tag(on + ' sur ' + list.length + ' en ligne') : '';
    const entries = list.map(r=>{
        const m=stats[r.id], state=stateOf(m);
        const reading=state==='ok'
            ? '<div class="load">RAM '+m.ram+' %'+meter(m.ram)+'</div>'
            : tag(state==='red'?'Échec':state==='gold'?'Ancien':r.host?'Non testé':'',state);
        return btn('detail:'+r.id,'<span class="stack">'+mark(state)+textPair(r.name,r.host||'Adresse à ajouter')+
            '</span>'+reading+ic('next',14),'server');
    }).join('');
    const controls = list.length
        ? '<div class="panelbottom"><small>'+(demo?'Mesures simulées':!native?'Registre local':run?'Toutes les 60 s':'Contrôle manuel')+
          '</small>'+btn('ssh',(demo||!native?'Voir les serveurs':'Superviser')+ic('next',14),'plain')+'</div>'
        : '<p class="aside-note">Ajoutez un serveur pour renseigner son adresse et ses accès SSH.</p>'+
          btn('new:vps',ic('plus',15)+'Ajouter un serveur','aside-link');
    $('#servers').innerHTML='<div class="heading panelhead"><h2>'+ic('vps',19)+'Serveurs SSH</h2>'+info+'</div><div>'+entries+'</div>'+controls;
}
function drawCloud() {
    const head='<div class="heading panelhead"><h2>'+ic('nc',23)+'Nextcloud</h2></div>';
    if(!cloud){
        const saved=records.find(r=>r.type==='cloud');
        const text=native?'Connectez votre dossier pour consulter l’espace utilisé et les derniers fichiers.':
            saved?'Consultez votre abonnement ici. Le suivi des fichiers se fait dans l’application Windows.':'Ajoutez la date de renouvellement de votre stockage.';
        const actionLink=native?btn('connect:cloud','Connecter Nextcloud','aside-link'):
            saved?btn('detail:'+saved.id,'Voir l’abonnement','aside-link'):btn('new:cloud',ic('plus',15)+'Ajouter Nextcloud','aside-link');
        $('#cloud').innerHTML=head+'<p class="aside-note">'+text+'</p>'+actionLink;
        return;
    }
    const list=cloud.entries.filter(f=>!f.folder);
    const total=cloud.used!=null&&cloud.free!=null?cloud.used+cloud.free:null;
    const pct=total?Math.round(100*cloud.used/total):null;
    const summary='<div class="quota"><div class="between"><div><span class="big">'+bytes(cloud.used)+'</span><small>'+
        (total?'sur '+bytes(total):'· quota indisponible')+'</small></div>'+(total?tag(pct+' %'):'')+
        '</div>'+(total?meter(pct):'')+'</div>';
    const rows=list.slice(0,2).map(f=>btn('files','<span class="stack">'+ic('file',17)+textPair(f.name,bytes(f.size))+
        '</span><span class="stamp">'+age(f.modified)+'</span>','file')).join('');
    $('#cloud').innerHTML=head+summary+'<div class="filesLabel">Derniers fichiers modifiés</div>'+
        (rows||'<p class="aside-note">Aucun fichier à ce niveau.</p>')+
        '<div class="panelbottom"><small>'+(demo?'Dossier fictif':cloudError?'Dernier relevé conservé':age(lastCloud))+
        '</small>'+btn('files','Voir le dossier'+ic('next',14),'plain')+'</div>';
}
function drawFoot() {
    const note=demo?'Exemple sans connexion':statusText||(native?'Données locales · Accès en lecture seule':'Registre local sur cet appareil');
    const actions = isStarting() ? btn('switch','Voir un exemple'+ic('next',14),'plain mode') :
        btn('calendar',ic('calendar',15)+'Exporter les rappels','plain')+
        (native&&!demo?btn('refresh',ic('sync',14)+'Actualiser','plain'):'');
    $('#foot').innerHTML='<span class="line">'+ic('lock',14)+esc(note)+'</span><div class="line">'+actions+'</div>';
}

const field = (k, label, v = '', extra = '') => `<label>${label}<input name="${k}" value="${esc(v)}" autocomplete="off" ${extra}></label>`;
const select = (k, label, choices, v) => `<label>${label}<select name="${k}">${Object.entries(choices).map(([key, value]) => `<option value="${key}" ${key === v ? 'selected' : ''}>${value}</option>`).join('')}</select></label>`;
const form = (id, body, label, extra = '') => `<form class="form" id="${id}" autocomplete="off">${body}<div class="toolbar">${extra}${btn('close', 'Annuler')}<button class="primary" type="submit">${label}</button></div></form>`;
function frenchDate(isoValue) {
    return isoValue ? isoValue.split('-').reverse().join('/') : '';
}
function readDate(text) {
    const s = text.trim();
    if (!s || validDate(s)) return s;
    const match = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(s);
    if (match) {
        const value = match[3]+'-'+match[2].padStart(2,'0')+'-'+match[1].padStart(2,'0');
        if (validDate(value)) return value;
    }
    throw Error('Indiquez une date valide au format jour/mois/année.');
}
function dateControl(value) {
    return '<div class="datefield"><label for="dateText">Date d’expiration</label><div class="datebox">'+
        '<input id="dateText" name="date" type="text" maxlength="10" placeholder="jj/mm/aaaa" autocomplete="off" value="'+esc(frenchDate(value))+'">'+
        '<input id="dateWidget" type="date" tabindex="-1" aria-label="Calendrier" min="1900-01-01" max="9999-12-31" value="'+esc(value)+'">'+
        '<button type="button" id="pickDate" class="round" aria-label="Choisir dans le calendrier" title="Choisir dans le calendrier">'+ic('calendar',16)+'</button></div></div>';
}
function wireDate() {
    const input = $('#dateText'), chooser = $('#dateWidget');
    $('#pickDate').addEventListener('click', () => {
        try { chooser.value = readDate(input.value); } catch { chooser.value=''; }
        if (!chooser.showPicker) {
            input.focus();
            return;
        }
        chooser.showPicker();
    });
    chooser.addEventListener('change', () => { input.value = frenchDate(chooser.value); input.focus(); });
    input.addEventListener('blur',()=>{try { input.value = frenchDate(readDate(input.value)); } catch { /* Contrôle à l’enregistrement. */ }});
}
function edit(id, type = 'vps') {
    const r = records.find(x => x.id === id) || { type, name: '', plan: '', mode: 'unknown', date: '', port: 22 };
    show(id ? 'Modifier l’abonnement' : 'Ajouter un abonnement', form('edit', `<input type="hidden" name="id" value="${r.id || ''}">` +
        (demo ? '<p>Exemple temporaire. Pour conserver un abonnement, passez à « Mes données ».</p>' : '') +
        select('type', 'Service LWS', types, r.type) + field('name', 'Nom du service', r.name, 'required maxlength="90" placeholder="Ex. VPS Production"') +
        field('plan', 'Offre ou description (facultatif)', r.plan, 'maxlength="100" placeholder="Ex. VPS KVM"') +
        `<div class="two">${dateControl(r.date)}${select('mode', 'Renouvellement', modes, r.mode)}</div>
 <details id="sshFields" ${r.host ? 'open' : ''}><summary>Accès SSH (facultatif)</summary><div class="fields">${field('host', 'Adresse du serveur', r.host, 'maxlength="253" placeholder="vps.exemple.fr"')}<div class="two">${field('user', 'Utilisateur SSH', r.user, 'maxlength="64" placeholder="suivi"')}${field('port', 'Port', r.port, 'type="number" min="1" max="65535"')}</div><p>La connexion nécessite une clé déjà reconnue par OpenSSH. Elle démarre sur demande dans l’application Windows.</p></div></details>
 <p>Utilisez la date indiquée dans LWS Panel. Vous pouvez aussi la renseigner plus tard.</p>` +
        (r.source === 'lws' ? '<p class="gold">Modifier le nom, le type ou la date détache cette fiche de la synchronisation LWS.</p>' : ''), 'Enregistrer', id ? btn('remove:' + id, 'Retirer', 'danger plain') : ''));
    wireDate();
    $('#edit [name=name]').focus();
    function adjust() { const v = $('#edit [name=type]').value === 'vps'; $('#sshFields').className = ''; $('#sshFields').hidden = !v; $('#sshFields').querySelectorAll('input').forEach(e => e.disabled = !v); }
    $('#edit [name=type]').onchange = adjust;
    adjust();
}
function detail(id) {
    const r = records.find(x => x.id === id);
    if (!r)
        return;
    const m = stats[id], d = days(r.date);
    const origin = demo ? 'Exemple fictif' : r.source === 'lws' ? 'API LWS · hébergement · ' + stamp(r.synced) : 'Saisie locale';
    let html = `<div class="block"><div class="between"><span class="stack">${sym(r.type)}${esc(r.plan || types[r.type])}</span>${tag(dueLabel(d), tone(d))}</div>${pair('Expiration', date(r.date, { day: 'numeric', month: 'long', year: 'numeric' }))}${pair('Renouvellement', modes[r.mode])}${pair('Source', origin)}</div>`;
    if (r.source === 'lws')
        html += '<p>La date est celle de l’hébergement associé. Vérifiez la date propre au domaine dans LWS Panel si vos contrats sont distincts.</p>';
    if (r.missing)
        html += '<p class="red">Fiche absente de la dernière synchronisation. Confirmez sa validité dans LWS Panel.</p>';
    if (d < 0)
        html += '<p class="gold">La date enregistrée est dépassée. Vérifiez le renouvellement avant de modifier cette fiche.</p>';
    if (r.type === 'vps') {
        html += '<div class="block"><h3>Mesures SSH</h3>';
        if (r.host)
            html += pair('Accès', r.user + '@' + r.host + ' · ' + r.port) +
                (m?.error ? `<p class="red">${esc(m.error)}</p>` : m ? pair('Mémoire utilisée', m.ram + ' %') + pair('Disque racine utilisé', m.disk + ' %') + pair('Charge sur 1 minute', String(m.load).replace('.', ',')) + pair('Depuis le démarrage', Math.floor(m.uptime / 86400) + ' j ' + Math.floor(m.uptime / 3600) % 24 + ' h ' + Math.floor(m.uptime / 60) % 60 + ' min') +
                    pair('Relevé', demo ? 'Simulation' : stamp(m.time)) : '<p>Aucune mesure pour le moment.</p>') + (demo ? '' : native ? btn('test:' + id,ic('pulse')+'Contrôler maintenant') : '<p>Les mesures SSH sont disponibles dans l’application Windows.</p>');
        else
            html += '<p>Complétez l’adresse et l’utilisateur SSH pour activer les mesures.</p>';
        html += '</div>';
    }
    if (r.type === 'cloud' && (native || demo))
        html += btn('files', ic('folder') + 'Dossier de sauvegardes Nextcloud');
    html += `<div class="toolbar">${r.date ? btn('calendar:' + id, ic('calendar', 16) + 'Rappels') : ''}${btn('edit:' + id, 'Modifier', 'primary')}</div>`;
    show(r.name, html);
}
function settings() {
    show('Réglages et connexions', `
 <p>${demo ? 'Les modifications de cet exemple sont temporaires.' : native ? 'Les connexions restent actives jusqu’à la fermeture de cette fenêtre ou la déconnexion.' : 'Le registre fonctionne hors ligne. Utilisez l’application Windows pour les connexions aux services.'}</p>
 ${demo ? pick('switch', 'layers', 'Passer à mes données', 'Ouvrir mon registre local') : btn('mode','Voir un exemple','plain')}
 ${pick('connect:lws', 'domain', 'API client LWS', lws ? 'Connecté · dernière lecture ' + stamp(lastLws) : 'Importer les domaines et les dates d’hébergement')}
 ${pick('ssh', 'vps', 'Serveurs SSH', run ? 'Surveillance toutes les 60 secondes' : 'Vérifier les accès et les indicateurs Linux')}
 ${pick('connect:cloud', 'nc', 'Nextcloud', cloud && !demo ? 'Connecté · dernière lecture ' + stamp(lastCloud) : 'Consulter le dossier par WebDAV')}
 <h3>Abonnements</h3>
 ${btn('calendar', ic('calendar', 16) + 'Exporter les rappels (.ics)')}
 ${btn('inventory', ic('download', 16) + 'Exporter le registre (.json)')}
 ${demo ? '' : btn('import', ic('upload', 16) + 'Importer un registre (.json)')}
 <p class="minor">Les exports contiennent les adresses et comptes SSH saisis. Conservez-les dans un dossier privé.</p>`);
}
function sshPanel() {
    const list = active().filter(s => s.host);
    show('Supervision SSH', `<p>${demo ? 'Les indicateurs et adresses de cette vue sont fictifs.' : !native ? 'La version Windows interroge les serveurs Linux via OpenSSH. L’aperçu reste hors ligne.' : 'Le contrôle utilise les clés de votre agent ou les clés par défaut d’OpenSSH et exige un hôte déjà vérifié. La surveillance reste active pendant cette session.'}</p>
 ${active().map(s => pick('detail:' + s.id, 'vps', esc(s.name), esc(s.host || 'Accès à compléter'))).join('')}
 ${!demo && native && list.length ? btn('monitor', run ? 'Suspendre les contrôles' : 'Surveiller toutes les 60 s', 'primary') + btn('scan', 'Contrôler une fois') : ''}
 ${btn('new:vps', ic('plus') + 'Ajouter un VPS')}`);
}
function connect(which) {
    if (!native || demo) {
        show(which === 'lws' ? 'API client LWS' : which === 'ssh' ? 'Accès SSH' : 'Accès Nextcloud', `<p>${demo ? 'La démonstration ne contacte aucun service. ' : ''}${!native ? 'Les connexions sont réservées à l’application Windows en Rust. Vous pouvez déjà saisir les dates de LWS Panel et exporter vos rappels.' : 'Passez à vos données pour ouvrir la connexion.'}</p>${demo ? btn('switch', 'Passer à mes données', 'primary') : btn('new:' + (which === 'lws' ? 'domain' : which === 'ssh' ? 'vps' : 'cloud'), 'Ajouter manuellement', 'primary')}`);
        return;
    }
    const api = which === 'lws', linked = api ? lws : cloud;
    if (linked) {
        show(api ? 'API client LWS' : 'Nextcloud', `<p>Dernière lecture réussie le ${stamp(api ? lastLws : lastCloud)}. ${api ? 'Les fiches importées resteront dans le registre après déconnexion.' : 'Les métadonnées consultées seront retirées de la mémoire de l’interface.'}</p>${btn('sync:' + which, 'Actualiser maintenant', 'primary')}${btn('off:' + which, 'Déconnecter')}`);
        return;
    }
    const description = api ? 'Utilisez le numéro client et la clé API de production, après autorisation de votre adresse IP dans LWS Panel. Seule la liste des hébergements est demandée. Les fiches manuelles sont prioritaires.' : 'Copiez l’adresse HTTPS WebDAV du dossier à surveiller depuis Nextcloud. Vérifiez le domaine LWS avant de saisir un mot de passe d’application dédié.';
    show(api ? 'Connecter LWS' : 'Connecter Nextcloud', form('connect', `<input type="hidden" name="which" value="${which}"><p>${description}</p>` +
        (api ? '' : field('url', 'URL WebDAV du dossier', '', 'type="url" required placeholder="https://…/remote.php/dav/files/…/" maxlength="2048"')) +
        field('user', api ? 'N° client (sans LWS-)' : 'Identifiant Nextcloud', '', api ? 'required inputmode="numeric" pattern="[0-9]+" maxlength="20"' : 'required maxlength="255"') +
        `<label>${api ? 'Clé API LWS' : 'Mot de passe d’application'}<input name="key" required autocomplete="new-password" type="password" maxlength="1024"></label>
 <p>Le secret reste en mémoire pour la session. Actualisation ${api ? 'toutes les 6 heures' : 'toutes les 5 minutes'}. Aucun paiement ni changement à distance.</p>`, 'Connecter en lecture seule'));
}
function files() {
    if (!cloud) {
        connect('cloud');
        return;
    }
    const here = dir.join('/');
    show('Sauvegardes Nextcloud', `<p>${demo ? 'Dossier de démonstration. ' : ''}Les dates sont celles des dernières modifications. La présence d’un fichier ne garantit pas que la sauvegarde peut être restaurée.</p>
 <div class="between">${dir.length ? btn('up', ic('back', 15) + 'Retour') : ''}<strong class="ellipsis">/${esc(here)}</strong><small>${cloud.entries.length} élément(s)</small></div>
 <label class="search">${ic('search', 17)}<input type="search" style="max-width:none" id="searchFiles" placeholder="Filtrer ce dossier"></label>
 <div id="entries"></div>${!demo ? btn('sync:cloud', ic('sync', 16) + 'Actualiser ce dossier') : ''}`, true);
    let limit = 100;
    function paint() {
        const q = $('#searchFiles').value.toLowerCase();
        const entries = cloud.entries.map((f, i) => [f, i]).filter(([f]) => f.name.toLowerCase().includes(q));
        $('#entries').innerHTML = entries.slice(0, limit).map(([f, i]) => { const body = `<span class="stack">${ic(f.folder ? 'folder' : 'file')}${textPair(f.name, stamp(f.modified))}</span>`; return f.folder ? btn('folder:' + i, body + ic('next', 15), 'file') : `<div class="file">${body}<small>${bytes(f.size)}</small></div>`; }).join('') || '<p>Aucun élément à afficher.</p>';
        if (entries.length > limit) {
            $('#entries').insertAdjacentHTML('beforeend', '<button type="button" id="more">Afficher la suite</button>');
            $('#more').onclick = () => { limit += 100; paint(); };
        }
    }
    $('#searchFiles').oninput = () => { limit = 100; paint(); };
    paint();
}
// Fusion conservatrice. Une fiche manuelle reste prioritaire sur les données API.
function merge(input) {
    const result = records.map(r => ({ ...r })), seen = new Set();
    let count = 0, skips = 0;
    const key = r => r.type + '|' + r.name.toLowerCase();
    const known = new Map(result.map(r => [key(r), r]));
    for (const item of input) {
        const row = verify({ name: item.domain, type: 'domain', plan: (item.package || 'Hébergement LWS').slice(0, 100), mode: 'unknown', date: item.date_expiration || '', host: '', user: '', port: 22 });
        const k = key(row), prev = known.get(k);
        seen.add(k);
        if (prev && prev.source !== 'lws') {
            skips++;
            continue;
        }
        if (!prev) {
            result.push(row);
            known.set(k, row);
        }
        Object.assign(prev || row, { source: 'lws', synced: Date.now(), missing: false, plan: row.plan, date: row.date });
        count++;
    }
    for (const r of result)
        if (r.source === 'lws' && !seen.has(key(r)))
            r.missing = true;
    if (result.length > 5000)
        throw Error('Le registre dépasse la limite de 5 000 abonnements.');
    commit(result);
    return count + ' fiche(s) LWS actualisée(s)' + (skips ? ', ' + skips + ' fiche(s) manuelle(s) conservée(s)' : '');
}
async function sync(which, login = null, path = dir) {
    if (!native || demo)
        return;
    const api = which === 'lws', epoch = session, prevCloud = cloud;
    try {
        if (api) {
            const data = await call('hosting', { login });
            if (epoch !== session || !login && !lws)
                return;
            lws = true;
            statusText = merge(data);
            lastLws = Date.now();
            nextLwsTry = 0;
            lwsError = '';
        }
        else {
            const data = await call('dav', { login, path });
            if (epoch !== session || !login && prevCloud !== cloud)
                return;
            cloud = data;
            dir = path;
            lastCloud = Date.now();
            nextCloudTry = 0;
            cloudError = '';
            statusText = 'Nextcloud actualisé · ' + stamp(lastCloud);
        }
    }
    catch (e) {
        if (epoch !== session || !login && (api ? !lws : !cloud))
            return;
        if (api)
            lwsError = 'LWS · ' + String(e);
        else
            cloudError = 'Nextcloud · ' + String(e);
        throw e;
    }
    finally {
        render();
    }
}
async function test(r) {
    if (!native || demo || !r.host)
        return;
    const { user, host, port } = r;
    const id = r.id, epoch = session;
    let measured;
    try {
        measured = { ...await call('metrics', { target: { user, host, port } }), time: Date.now() };
    }
    catch (e) {
        measured = { error: String(e), time: Date.now() };
    }
    if (epoch === session && records.some(x => x.id === id && x.host === host && x.port === port && x.user === user))
        stats[id] = measured;
}
async function scan(list = active().filter(r => r.host), auto = false) {
    let n = 0;
    const epoch = session;
    const worker = async () => {
        while (n < list.length && session === epoch && (!auto || run)) {
            const r = list[n++];
            if (!records.some(x => x.id === r.id))
                continue;
            await test(r);
            drawServers();
        }
    };
    await Promise.all(Array.from({ length: Math.min(3, list.length) }, worker));
    if (list.length && epoch === session) {
        statusText = 'Dernier contrôle SSH · ' + stamp(Date.now());
        drawFoot();
    }
}
function icsEscape(s) { return s.replaceAll('\\', '\\\\').replaceAll(';', '\\;').replaceAll(',', '\\,').replace(/[\r\n]+/g, '\\n'); }
// iCalendar UTF-8. Les lignes sont repliées à 75 octets, continuations comprises.
function calendar(rows) {
    const lines = ['BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//S-view//Echeances LWS//FR', 'CALSCALE:GREGORIAN'];
    const prefix = demo ? 'DEMO - ' : '';
    for (let r of rows) {
        if (!r.date)
            continue;
        lines.push('BEGIN:VEVENT', 'UID:' + r.id + '@suivi-lws.local', 'DTSTAMP:' + new Date().toISOString().replace(/[-:]/g, '').split('.')[0] + 'Z', 'DTSTART;VALUE=DATE:' + r.date.replaceAll('-', ''), 'SUMMARY:' + prefix + 'Échéance LWS · ' + icsEscape(r.name), 'DESCRIPTION:Vérifier la date et le renouvellement (' + modes[r.mode] + ') dans le panneau LWS.', 'TRANSP:TRANSPARENT');
        for (let n of [30, 7, 1])
            lines.push('BEGIN:VALARM', 'TRIGGER:-P' + n + 'D', 'ACTION:DISPLAY', 'DESCRIPTION:' + prefix + icsEscape(r.name) + ' · échéance LWS dans ' + n + ' j', 'END:VALARM');
        lines.push('END:VEVENT');
    }
    lines.push('END:VCALENDAR');
    return lines.map(s => { let l = '', count = 0; for (const c of s) {
        const n = new TextEncoder().encode(c).length;
        if (count + n > 75) {
            l += '\r\n ';
            count = 1;
        }
        l += c;
        count += n;
    } return l; }).join('\r\n') + '\r\n';
}
async function download(kind, data) {
    const cal = kind === 'ical';
    if (native) {
        const res = await call('export_file', { kind, data });
        if (!res.saved)
            return;
    }
    else {
        const a = document.createElement('a');
        a.href = URL.createObjectURL(new Blob([data], { type: cal ? 'text/calendar;charset=utf-8' : 'application/json' }));
        a.download = (demo ? 'Demo-' : '') + (cal ? 'S-view-Echeances.ics' : 'S-view-Abonnements.json');
        a.click();
        setTimeout(() => URL.revokeObjectURL(a.href), 5000);
    }
    close();
    toast(cal ? 'Fichier prêt à importer dans votre agenda.' : 'Registre exporté.');
}
let pending = [];
$('#upload').onchange = async (e) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file || demo)
        return;
    try {
        if (file.size > 4 * 1024 * 1024)
            throw Error('Fichier trop volumineux.');
        const data = JSON.parse(await file.text());
        if (data.version !== 1 || data.demo !== false)
            throw Error('Choisissez un registre personnel exporté par cette application.');
        const known = new Set(records.map(r => r.type + r.name.toLowerCase()));
        pending = decode(data.records).filter(r => { let k = r.type + r.name.toLowerCase(); if (known.has(k))
            return false; known.add(k); return true; });
        if (!pending.length)
            throw Error('Aucun nouvel abonnement dans ce fichier.');
        if (records.length + pending.length > 5000)
            throw Error('Le registre dépasserait 5 000 abonnements.');
        show('Importer le registre', `<p>${pending.length} nouvel abonnement(s). Les doublons seront ignorés. Les dates seront manuelles et aucun accès SSH ne sera lancé.</p>${btn('confirmImport', 'Importer', 'primary')}`);
    }
    catch (e) {
        displayError(e);
    }
};
async function action(a) {
    const [cmd, id] = a.split(':');
    const r = records.find(x => x.id === id);
    switch (cmd) {
        case 'close':
            close();
            break;
        case 'mode':
            show('Espace de travail', `<p>${demo ? 'Les exemples sont temporaires. Votre registre personnel est enregistré séparément sur cet appareil.' : 'Vos abonnements sont enregistrés sur cet appareil. Le passage à la démonstration déconnecte les services et suspend la surveillance.'}</p>` + pick('switch', 'layers', demo ? 'Passer à mes données' : 'Voir la démonstration', demo ? 'Ouvrir le registre local' : 'Afficher des données fictives'));
            break;
        case 'switch':
            if (!demo && native) {
                for (const service of ['cloud', 'lws'])
                    await call('disconnect', { service });
            }
            close();
            start(!demo);
            break;
        case 'settings':
            settings();
            break;
        case 'reset':
            resetFilters();
            break;
        case 'soon':
            resetFilters();
            filters.when = 'soon';
            drawRows();
            break;
        case 'filters':
            show('Filtres et tri', form('filters', select('type', 'Type de service', { all: 'Tous les services', ...types }, filters.type) + select('when', 'Échéance', { all: 'Toutes les dates', soon: 'Sous 30 jours ou dépassée', late: 'Date dépassée', missing: 'Sans date' }, filters.when) + select('order', 'Trier par', { date: 'Échéance la plus proche', reverse: 'Échéance la plus lointaine', name: 'Nom du service' }, filters.order), 'Appliquer', btn('clear', 'Réinitialiser', 'plain')));
            break;
        case 'clear':
            close();
            resetFilters();
            break;
        case 'new':
            edit(null, id);
            break;
        case 'edit':
            edit(id);
            break;
        case 'detail':
            detail(id);
            break;
        case 'remove':
            show('Retirer du registre ?', `<p>La fiche « ${esc(r.name)} » sera retirée de cet appareil. L’abonnement LWS restera inchangé. Une fiche synchronisée pourra revenir lors du prochain import.</p><div class="toolbar">${btn('close', 'Annuler')}${btn('delete:' + id, 'Retirer la fiche', 'red')}</div>`);
            break;
        case 'delete':
            commit(records.filter(x => x.id !== id));
            delete stats[id];
            close();
            render();
            toast('Fiche retirée.');
            break;
        case 'ssh':
            sshPanel();
            break;
        case 'test':
            if (!native) {
                connect('ssh');
                break;
            }
            await test(r);
            render();
            detail(id);
            break;
        case 'scan':
            await scan();
            sshPanel();
            break;
        case 'monitor':
            run = !run;
            close();
            drawServers();
            if (run) {
                lastPoll = Date.now();
                await scan();
            }
            break;
        case 'files':
            files();
            break;
        case 'folder':
        case 'up': {
            const path = cmd === 'up' ? dir.slice(0, -1) : dir.concat(cloud.entries[+id].name);
            if (demo) {
                dir = path;
                cloud = dir.length ? { ...fakeCloud(), entries: [{ name: 'archives.zip', modified: Date.now() - 7 * day, size: 8000000000 }] } : fakeCloud();
                drawCloud();
            }
            else
                await sync('cloud', null, path);
            files();
            break;
        }
        case 'connect':
            connect(id);
            break;
        case 'sync':
            await sync(id);
            if (id === 'cloud')
                files();
            else {
                close();
                toast(statusText);
            }
            break;
        case 'off':
            await call('disconnect', { service: id });
            if (id === 'cloud') {
                dir = [];
                cloud = null;
                lastCloud = 0;
                cloudError = '';
            }
            else {
                lws = false;
                lastLws = 0;
                lwsError = '';
            }
            statusText = 'Service déconnecté';
            close();
            render();
            break;
        case 'refresh': {
            const enabled = !!(lws || cloud || active().some(v => v.host));
            if (!enabled) {
                settings();
                break;
            }
            const jobs = [scan()];
            if (lws)
                jobs.push(sync('lws'));
            if (cloud)
                jobs.push(sync('cloud'));
            await Promise.allSettled(jobs);
            render();
            toast('Contrôles terminés.');
            break;
        }
        case 'inventory':
            await download('inventory', JSON.stringify({ version: 1, demo, records }, null, 2));
            break;
        case 'import':
            $('#upload').click();
            break;
        case 'confirmImport':
            run = false;
            commit(records.concat(pending));
            pending = [];
            close();
            resetFilters();
            render();
            toast('Import terminé. Surveillance SSH suspendue.');
            break;
        case 'calendar': {
            const n = records.filter(x => x.date && (!id || id === x.id)).length;
            show('Rappels de renouvellement', `<p>${demo ? 'Démonstration · Les rappels porteront la mention DEMO. ' : ''}${n ? n + ' échéance(s) datée(s). Importez le fichier dans votre agenda pour obtenir des rappels 30 jours, 7 jours et 1 jour avant chaque échéance.' : 'Aucune échéance datée à exporter.'}</p><p>Les rappels dépendent de votre agenda. Réimportez les dates après un renouvellement et vérifiez les anciens événements.</p>${n ? btn('ical:' + (id || ''), ic('download') + 'Exporter le calendrier', 'primary') : btn('new', 'Ajouter un abonnement', 'primary')}`);
            break;
        }
        case 'ical':
            await download('ical', calendar(records.filter(x => !id || x.id === id)));
            break;
    }
}
async function submit(f) {
    const val = Object.fromEntries(new FormData(f));
    if (f.getAttribute('id') === 'edit') {
        val.date=readDate(val.date);
        let prev = records.find(r => r.id === val.id);
        const row = verify({ ...val, name: val.name.trim(), plan: val.plan.trim(), host: (val.host || '').trim(), user: (val.user || '').trim(), port: Number(val.port || 22) });
        if (records.some(r => r.id !== val.id && r.type === val.type && r.name.toLowerCase() === row.name.toLowerCase()))
            throw Error('Ce service existe déjà. Donnez-lui un nom distinct.');
        if (prev) {
            row.id = prev.id;
            if (prev.source === 'lws' && row.name === prev.name && row.date === prev.date && row.type === prev.type)
                Object.assign(row, { source: 'lws', synced: prev.synced, missing: prev.missing });
            commit(records.map(r => r === prev ? row : r));
            if (row.host !== prev.host || row.user !== prev.user || row.port !== prev.port) {
                delete stats[row.id];
                run = false;
            }
        }
        else {
            if (records.length >= 5000)
                throw Error('Limite de 5 000 fiches.');
            commit([...records, row]);
            if (row.host)
                run = false;
        }
        close();
        resetFilters();
        render();
        toast(demo ? 'Exemple modifié pour cette session.' : 'Abonnement enregistré sur cet appareil.');
    }
    else if (f.getAttribute('id') === 'filters') {
        filters = val;
        close();
        drawRows();
    }
    else if (f.getAttribute('id') === 'connect') {
        const which = val.which;
        delete val.which;
        f.elements.key.value = '';
        await sync(which, val, []);
        close();
        toast(statusText);
    }
}
async function handle(fn, el) {
    if (busy)
        return;
    busy = true;
    if (el) {
        el.disabled = true;
        el.setAttribute('aria-busy', 'true');
    }
    const delay = setTimeout(() => { if (el) {
        el.dataset.old = el.innerHTML;
        el.textContent = 'En cours…';
    } }, 250);
    try {
        if ($('#problem'))
            $('#problem').textContent = '';
        await fn();
    }
    catch (e) {
        displayError(e);
    }
    finally {
        busy = false;
        clearTimeout(delay);
        if (el) {
            if (el.dataset.old) {
                el.innerHTML = el.dataset.old;
                delete el.dataset.old;
            }
            el.disabled = false;
            el.removeAttribute('aria-busy');
        }
    }
}
document.addEventListener('click', e => { const el = e.target.closest('[data-act]'); if (el)
    handle(() => action(el.dataset.act), el);
else if (e.target === dialog && !busy)
    close(); });
dialog.addEventListener('cancel', e => { e.preventDefault(); if (!busy)
    close(); });
document.addEventListener('submit', e => { e.preventDefault(); handle(() => submit(e.target), e.submitter); });
$('#q').addEventListener('input', drawRows);
$('#mag').innerHTML = ic('search', 16);
$('#filter').innerHTML = ic('filter', 18);
// Toujours ouvrir le registre local. Les données fictives ne sont chargées que sur demande.
document.documentElement.classList.toggle('native',native);
start(false);
let polling = false, lastDay = iso(), lastPoll = 0, nextCloudTry = 0, nextLwsTry = 0;
setInterval(async () => {
    if (busy || polling || dialog.open)
        return;
    if (lastDay !== iso()) {
        lastDay = iso();
        render();
    }
    drawServers();
    drawCloud();
    if (!native || demo)
        return;
    const now = Date.now(), jobs = [];
    if (run && now - lastPoll >= 60000) {
        lastPoll = now;
        jobs.push(scan(undefined, true));
    }
    if (cloud && now - lastCloud >= 300000 && now >= nextCloudTry) {
        nextCloudTry = now + 300000;
        jobs.push(sync('cloud'));
    }
    if (lws && now - lastLws >= 21600000 && now >= nextLwsTry) {
        nextLwsTry = now + 21600000;
        jobs.push(sync('lws'));
    }
    if (jobs.length) {
        polling = true;
        try {
            await Promise.allSettled(jobs);
        }
        finally {
            polling = false;
            render();
        }
    }
}, 10000);
