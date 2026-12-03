// Tests de l'API : npm test
const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');

process.env.ADMIN_KEY = 'cle-de-test';
process.env.GAME_KEY = 'cle-jeu';
process.env.LIVE_INACTIF_MS = '600';
process.env.DATA_FILE = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'site-test-')), 'parties.json');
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

    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: -5, duree: 10, raison: 'temps' })).status, 400, 'score négatif refusé');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 5, duree: 10, raison: 'autre' })).status, 400, 'raison inconnue refusée');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 420, duree: 180, raison: 'temps' })).status, 200);
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/fin', { score: 9999, duree: 1, raison: 'temps' })).status, 200);
    assert.strictEqual((await appel('POST', '/api/parties/partie-bbbb-2/fin', { score: 0, duree: 60, raison: 'ruine' })).status, 200);

    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/nom', { nom: 'abc' })).status, 400, 'minuscules refusées');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/nom', { nom: '<b>' })).status, 400, 'HTML refusé');
    assert.strictEqual((await appel('POST', '/api/parties/partie-aaaa-1/nom', { nom: 'AB♥' })).status, 200);

    // Classement : la fin déjà enregistrée n'est pas écrasée (420 et pas 9999)
    const scores = (await appel('GET', '/api/scores')).json;
    assert.strictEqual(scores.length, 2);
    assert.deepStrictEqual([scores[0].nom, scores[0].score], ['AB♥', 420]);
    assert.deepStrictEqual([scores[1].nom, scores[1].score], ['---', 0]);

    // Stats
    const s = (await appel('GET', '/api/stats')).json;
    assert.strictEqual(s.lancees, 3);
    assert.strictEqual(s.terminees, 2);
    assert.strictEqual(s.enCours, 1);
    assert.strictEqual(s.abandonnees, 0);
    assert.strictEqual(s.dureeMoyenne, 120);
    assert.strictEqual(s.scoreMoyen, 210);
    assert.strictEqual(s.meilleurScore, 420);
    assert.deepStrictEqual(s.raisons, { temps: 1, ruine: 1 });
    assert.strictEqual(s.parJour.length, 7);
    assert.strictEqual(s.parJour[6].parties, 3);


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
    assert.strictEqual((await appel('POST', '/api/live', etatLive({ jetons: -1 }))).status, 400, 'jetons négatifs refusés');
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

    await appel('POST', '/api/live', etatLive({ jetons: 90, machine: '<script>', effet: 'Inconnu' }));
    const e2 = await prochainEtat();
    assert.deepStrictEqual([e2.jetons, e2.machine, e2.effet], [90, 'Autre', 'Aucun'], 'valeurs texte non reconnues neutralisées');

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

    // Persistance : le fichier contient bien les 5 parties
    assert.strictEqual(JSON.parse(fs.readFileSync(process.env.DATA_FILE, 'utf8')).length, 5);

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
