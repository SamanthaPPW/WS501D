// Tests de l'API : npm test
const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');

process.env.ADMIN_KEY = 'cle-de-test';
process.env.GAME_KEY = 'cle-jeu';
process.env.LIVE_INACTIF_MS = '600';
process.env.DATA_FILE = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'site-test-')), 'parties.json');
const st = require('./stats');
const moisPasse = st.moisFenetre()[3];
fs.writeFileSync(process.env.DATA_FILE, JSON.stringify([
  { id: 'ancienne-0001', debut: '2000-01-15T12:00:00.000Z', fin: '2000-01-15T12:03:00.000Z', duree: 180, score: 999, nom: 'OLD', raison: 'temps' },
  { id: 'moispasse-001', debut: moisPasse + '-15T12:00:00.000Z', fin: moisPasse + '-15T12:01:00.000Z', duree: 60, score: 300, nom: 'PAS', raison: 'temps' },
]));
const app = require('./server');

const serveur = app.listen(0, async () => {
  const base = `http://localhost:${serveur.address().port}`;
  const appel = async (methode, url, corps, cle) => {
    // Le jeu joint toujours sa clé aux envois ; "cle: undefined" dans le corps permet de tester son absence
    if (methode === 'POST' && corps && typeof corps === 'object' && !('cle' in corps) && !url.startsWith('/api/config')) {
      corps = { ...corps, cle: 'cle-jeu' };
    }
    const r = await fetch(base + url, {
      method: methode,
      headers: { 'Content-Type': 'application/json', ...(cle ? { 'X-Admin-Key': cle } : {}) },
      body: corps ? JSON.stringify(corps) : undefined,
    });
    return { status: r.status, json: await r.json().catch(() => null) };
  };

  try {
    // Validation
    assert.strictEqual((await appel('POST', '/api/parties', { id: 'x' })).status, 400, 'id trop court refusé');
    assert.strictEqual((await appel('POST', '/api/parties/inconnu123/fin', { score: 1, duree: 1, raison: 'temps' })).status, 404);

    // Trois parties : deux terminées, une abandonnée (sans fin) qui vient de démarrer = en cours
    await appel('POST', '/api/parties', { id: 'partie-aaaa-1' });
    await appel('POST', '/api/parties', { id: 'partie-aaaa-1' }); // idempotent
    await appel('POST', '/api/parties', { id: 'partie-bbbb-2' });
    await appel('POST', '/api/parties', { id: 'partie-cccc-3' });

    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 1.5, duree: 10, raison: 'temps' })).status, 400, 'score non entier refusé');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 1e12, duree: 10, raison: 'temps' })).status, 400, 'score démesuré refusé');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 5, duree: 10, raison: 'autre' })).status, 400, 'raison inconnue refusée');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 420, duree: 180, raison: 'temps' })).status, 200);
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 9999, duree: 1, raison: 'temps' })).status, 200);
    assert.strictEqual((await appel('POST', '/api/parties/partie-bbbb-2/fin', { score: 0, duree: 60, raison: 'ruine' })).status, 200);

    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/nom', { nom: 'abc' })).status, 400, 'minuscules refusées');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/nom', { nom: '<b>' })).status, 400, 'HTML refusé');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/nom', { nom: 'AB♥' })).status, 200);

    // La partie de plus de 12 mois a été supprimée au démarrage, celle d'il y a 3 mois est conservée
    const scores = (await appel('GET', '/api/scores')).json;
    assert.deepStrictEqual(scores.map((x) => [x.nom, x.score]), [['AB♥', 420], ['PAS', 300], ['---', 0]], 'la fin déjà enregistrée n\'est pas écrasée (420 et pas 9999), l\'ancienne partie est purgée');

    // Accueil : tout ce qui est conservé
    const s = (await appel('GET', '/api/stats')).json;
    assert.deepStrictEqual([s.lancees, s.terminees, s.enCours, s.abandonnees], [4, 3, 1, 0]);
    assert.strictEqual(s.dureeMoyenne, 100);
    assert.strictEqual(s.scoreMoyen, 240);
    assert.deepStrictEqual([s.meilleurScore, s.pireScore], [420, 0]);
    assert.deepStrictEqual(s.meilleurs.map((x) => x.score), [420, 300, 0]);
    assert.deepStrictEqual(s.pires.map((x) => x.score), [0, 300, 420]);
    assert.deepStrictEqual([s.periode.de, s.periode.a], [st.moisFenetre()[11], st.moisFenetre()[0]]);
    assert.strictEqual(s.parMois.length, 12);
    assert.strictEqual(s.parMois[0].mois, st.moisFenetre()[11], 'du plus ancien au mois en cours');
    assert.strictEqual(s.parMois[11].parties, 3, '3 parties lancées ce mois-ci');
    assert.strictEqual(s.parMois[8].parties, 1, 'la partie d\'il y a 3 mois');
    assert.strictEqual(s.parMois[8].mois, moisPasse);

    // Score négatif : le jeu autorise la dette, le site doit l'enregistrer tel quel
    await appel('POST', '/api/parties', { id: 'partie-dddd-4' });
    assert.strictEqual((await appel('POST', '/api/parties/partie-dddd-4/fin', { score: -40, duree: 100, raison: 'ruine' })).status, 200, 'score négatif accepté');
    await appel('POST', '/api/parties/partie-dddd-4/nom', { nom: 'NEG' });
    const sn = (await appel('GET', '/api/stats')).json;
    assert.deepStrictEqual([sn.pireScore, sn.pires[0].nom, sn.pires[0].score], [-40, 'NEG', -40]);
    assert.strictEqual(sn.scoreMoyen, 170, 'la moyenne tient compte du score négatif');

    // Détail du mois en cours (par défaut) : seulement ce mois-ci + journal de toutes les parties
    const m = (await appel('GET', '/api/mois')).json;
    assert.strictEqual(m.mois, st.moisFenetre()[0]);
    assert.strictEqual(m.moisDisponibles.length, 12);
    assert.deepStrictEqual([m.lancees, m.terminees, m.enCours, m.pireScore, m.meilleurScore], [4, 3, 1, -40, 420]);
    assert.strictEqual(m.journal.total, 4);
    assert.deepStrictEqual([m.journal.page, m.journal.pages, m.journal.taille], [1, 1, 50]);
    assert.strictEqual(m.journal.lignes[0].statut, 'terminee', 'la partie la plus récente d\'abord');
    assert.ok(m.journal.lignes.some((x) => x.statut === 'en cours'), 'le journal contient aussi les parties en cours');
    assert.deepStrictEqual([m.suppression.mois, m.suppression.le], [st.moisFenetre()[11], st.moisSuivant(st.moisFenetre()[0]) + '-01']);

    // Mois passé : seulement la partie d'il y a 3 mois
    const mp = (await appel('GET', '/api/mois?mois=' + moisPasse)).json;
    assert.deepStrictEqual([mp.lancees, mp.scoreMoyen, mp.journal.total, mp.journal.lignes[0].nom], [1, 300, 1, 'PAS']);
    assert.strictEqual((await appel('GET', '/api/mois?mois=2000-01')).status, 404, 'mois supprimé : introuvable');
    assert.strictEqual((await appel('GET', '/api/mois?mois=abc')).status, 400, 'format de mois invalide');
    assert.strictEqual((await appel('GET', '/api/mois?page=99')).json.journal.page, 1, 'page hors limites ramenée à la dernière');

    // Téléchargement CSV
    const csv1 = await fetch(base + '/api/export?mois=' + moisPasse);
    assert.strictEqual(csv1.status, 200);
    assert.ok((csv1.headers.get('content-type') || '').startsWith('text/csv'));
    assert.ok((csv1.headers.get('content-disposition') || '').includes('casino-stats-' + moisPasse + '.csv'));
    const octets = Buffer.from(await csv1.arrayBuffer());
    assert.deepStrictEqual([...octets.subarray(0, 3)], [0xEF, 0xBB, 0xBF], 'BOM UTF-8 pour Excel');
    const texte1 = octets.toString('utf8');
    assert.ok(texte1.includes('Mois;Parties lancées;Parties terminées;'), 'en-tête en français');
    assert.strictEqual(texte1.trim().split('\r\n')[1], moisPasse + ';1;1;0;60;300;300;300');
    const csvTous = (await (await fetch(base + '/api/export?mois=tous')).text()).trim().split('\r\n');
    assert.strictEqual(csvTous.length, 13, 'en-tête + 12 mois');
    assert.strictEqual((await fetch(base + '/api/export?mois=2000-01')).status, 404);

    // ---------- Réglages ----------
    const KEY = 'cle-de-test';
    const c0 = (await appel('GET', '/api/config')).json;
    assert.deepStrictEqual([c0.revision, c0.dureePartie, c0.jetonsDepart, c0.niveau], [0, 180, 100, 'normal'], 'valeurs par défaut');

    assert.strictEqual((await appel('POST', '/api/config', { dureePartie: 200 })).status, 401, 'sans clé : refusé');
    assert.strictEqual((await appel('POST', '/api/config', { dureePartie: 200 }, 'mauvaise')).status, 401, 'mauvaise clé : refusé');
    assert.strictEqual((await appel('GET', '/api/admin/verif', null, KEY)).status, 200);
    assert.strictEqual((await appel('GET', '/api/admin/verif', null, 'x')).status, 401);

    assert.strictEqual((await appel('POST', '/api/config', { dureePartie: 50 }, KEY)).status, 400, 'durée trop courte');
    assert.strictEqual((await appel('POST', '/api/config', { dureePartie: '200' }, KEY)).status, 400, 'durée en texte');
    assert.strictEqual((await appel('POST', '/api/config', { niveau: 'impossible' }, KEY)).status, 400, 'niveau inconnu');
    assert.strictEqual((await appel('POST', '/api/config', { couleurGomme: 'rouge' }, KEY)).status, 400, 'couleur invalide');
    assert.strictEqual((await appel('POST', '/api/config', { piratage: 1 }, KEY)).status, 400, 'réglage inconnu');
    assert.strictEqual((await appel('POST', '/api/config', {}, KEY)).status, 400, 'corps vide');
    assert.strictEqual((await appel('GET', '/api/config')).json.revision, 0, 'rien n\'a changé après les refus');

    const c1 = (await appel('POST', '/api/config', { dureePartie: 240, niveau: 'difficile', couleurGomme: '#aa00ff' }, KEY)).json;
    assert.deepStrictEqual([c1.revision, c1.dureePartie, c1.niveau, c1.couleurGomme, c1.jetonsDepart], [1, 240, 'difficile', '#AA00FF', 100]);
    assert.strictEqual((await appel('POST', '/api/config', { dureePartie: 240 }, KEY)).json.revision, 1, 'même valeur : pas de nouvelle révision');
    assert.strictEqual((await appel('GET', '/api/config')).json.dureePartie, 240, 'le jeu lit la nouvelle valeur');

    const c2 = (await appel('POST', '/api/config/reset', null, KEY)).json;
    assert.deepStrictEqual([c2.revision, c2.dureePartie, c2.niveau], [2, 180, 'normal'], 'réinitialisation');
    await appel('POST', '/api/config', { jetonsDepart: 250 }, KEY);
    assert.strictEqual(JSON.parse(fs.readFileSync(path.join(path.dirname(process.env.DATA_FILE), 'config.json'), 'utf8')).jetonsDepart, 250, 'config sauvegardée');


    // ---------- Clé du jeu ----------
    assert.strictEqual((await appel('POST', '/api/parties', { id: 'partie-zzzz-9', cle: undefined })).status, 401, 'sans clé du jeu : refusé');
    assert.strictEqual((await appel('POST', '/api/parties', { id: 'partie-zzzz-9', cle: 'fausse' })).status, 401, 'mauvaise clé du jeu : refusé');
    assert.strictEqual((await appel('POST', '/api/live', { cle: undefined })).status, 401, 'live sans clé : refusé');
    assert.strictEqual((await appel('GET', '/api/scores')).status, 200, 'lecture publique sans clé');
    assert.strictEqual((await appel('GET', '/api/config')).status, 200, 'config publique sans clé');

    // ---------- Partie en direct ----------
    const etatLive = (n = {}) => ({ id: 'partie-live-0001', jetons: 120, temps: 150, multiplicateur: 2, serie: 1, machine: 'Slot', effet: 'Jackpot', effetTours: 2, gomme: 0.86, ...n });
    assert.strictEqual((await appel('GET', '/api/live')).json.actif, false, 'aucune partie au départ');
    assert.strictEqual((await appel('POST', '/api/live', etatLive({ jetons: 1.5 }))).status, 400, 'jetons non entiers refusés');
    assert.strictEqual((await appel('POST', '/api/live', etatLive({ temps: 99999 }))).status, 400, 'temps hors limites refusé');
    assert.strictEqual((await appel('POST', '/api/live', etatLive({ gomme: 2 }))).status, 400, 'gomme hors limites refusée');
    assert.strictEqual((await appel('POST', '/api/live', etatLive({ id: 'x' }))).status, 400, 'id invalide refusé');
    assert.strictEqual((await appel('GET', '/api/live')).json.actif, false, 'rien n\'est diffusé après des refus');

    // Flux en temps réel : on lit les messages un par un
    const ctrl = new AbortController();
    const flux = await fetch(base + '/api/live/stream', { signal: ctrl.signal });
    assert.strictEqual(flux.headers.get('content-type'), 'text/event-stream');
    const lecteur = flux.body.getReader();
    let tampon = '';
    const prochainEtat = async () => {
      for (;;) {
        const m = tampon.match(/event: etat\ndata: (.*)\n\n/);
        if (m) { tampon = tampon.slice(tampon.indexOf(m[0]) + m[0].length); return JSON.parse(m[1]); }
        const { value, done } = await Promise.race([lecteur.read(), new Promise((_, rej) => setTimeout(() => rej(new Error('flux : délai dépassé')), 3000))]);
        if (done) throw new Error('flux fermé');
        tampon += Buffer.from(value).toString('utf8');
      }
    };
    assert.strictEqual((await prochainEtat()).actif, false, 'le flux envoie l\'état actuel dès la connexion');

    assert.strictEqual((await appel('POST', '/api/live', etatLive())).status, 200);
    const e1 = await prochainEtat();
    assert.deepStrictEqual([e1.actif, e1.jetons, e1.temps, e1.machine, e1.effet, e1.gomme], [true, 120, 150, 'Slot', 'Jackpot', 0.86]);
    assert.strictEqual(e1.id, undefined, 'l\'id de la partie n\'est pas diffusé');
    assert.strictEqual(e1.plafond, 5, 'le plafond du multiplicateur (réglage) est diffusé');
    assert.strictEqual((await appel('GET', '/api/live')).json.jetons, 120);

    await appel('POST', '/api/live', etatLive({ jetons: -25, machine: '<script>', effet: 'Inconnu' }));
    const e2 = await prochainEtat();
    assert.deepStrictEqual([e2.jetons, e2.machine, e2.effet], [-25, 'Autre', 'Aucun'], 'jetons négatifs (dette) acceptés, valeurs texte non reconnues neutralisées');

    // Fin de partie : l'état passe à "terminée" avec le score
    await appel('POST', '/api/parties', { id: 'partie-live-0001' });
    await appel('POST', '/api/parties/partie-live-0001/fin', { score: 90, duree: 100, raison: 'temps' });
    const e3 = await prochainEtat();
    assert.deepStrictEqual([e3.actif, e3.derniere.score, e3.derniere.raison, e3.derniere.duree, e3.derniere.nom], [false, 90, 'temps', 100, null]);
    // Le nom saisi après la fin de partie est rattaché au dernier score
    await appel('POST', '/api/parties/partie-live-0001/nom', { nom: 'ABC' });
    const e3b = await prochainEtat();
    assert.deepStrictEqual([e3b.actif, e3b.derniere.score, e3b.derniere.nom], [false, 90, 'ABC']);

    // Une ancienne partie qui se termine n'efface pas la partie en cours
    await appel('POST', '/api/live', etatLive({ id: 'partie-live-0002', jetons: 55 }));
    assert.strictEqual((await prochainEtat()).jetons, 55);
    await appel('POST', '/api/parties', { id: 'partie-vieille-3' });
    await appel('POST', '/api/parties/partie-vieille-3/fin', { score: 1, duree: 1, raison: 'ruine' });
    assert.strictEqual((await appel('GET', '/api/live')).json.actif, true, 'la partie en cours continue');

    // Sans nouvelles du jeu, la partie est considérée finie (délai raccourci à 600 ms pour le test)
    const e4 = await prochainEtat();
    assert.strictEqual(e4.actif, false, 'expiration sans nouvelles du jeu');
    assert.deepStrictEqual([e4.derniere.score, e4.derniere.nom], [90, 'ABC'], 'le dernier score reste affiché après expiration');
    ctrl.abort();

    // Persistance : le fichier contient bien les 7 parties (la plus ancienne a été purgée)
    assert.strictEqual(JSON.parse(fs.readFileSync(process.env.DATA_FILE, 'utf8')).length, 7);

    // ---------- Essais de clé admin : blocage après 10 échecs ----------
    let bloque = false;
    for (let i = 0; i < 15; i++) {
      const r = await appel('GET', '/api/admin/verif', null, 'devine-' + i);
      if (r.status === 429) { bloque = true; break; }
    }
    assert.ok(bloque, 'trop d\'essais de clé admin : bloqué');
    assert.strictEqual((await appel('GET', '/api/admin/verif', null, KEY)).status, 429, 'même la bonne clé est refusée pendant le blocage');

    console.log('Tous les tests passent.');
    serveur.close();
  } catch (e) {
    console.error('ECHEC :', e.stack);
    serveur.close();
    process.exit(1);
  }
});
