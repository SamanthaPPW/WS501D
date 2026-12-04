// Partie en direct : le jeu envoie son état toutes les secondes, les spectateurs le reçoivent en temps réel
// (Server-Sent Events : une connexion HTTP qui reste ouverte, sans bibliothèque supplémentaire).

const EFFETS = ['Aucun', 'Jackpot', 'Taxe', 'SerieProtegee', 'SerieBloquee', 'Assurance', 'DoublePeine', 'Museliere', 'GommeEnragee'];
const ID_VALIDE = /^[A-Za-z0-9-]{8,64}$/;
const MACHINE_VALIDE = /^[A-Za-z0-9 _-]{1,24}$/;
const MAX_SPECTATEURS = 200;
const DELAI_INACTIF_MS = parseInt(process.env.LIVE_INACTIF_MS, 10) || 8000; // sans nouvelles du jeu : plus de partie en cours

const entier = (v, min, max) => Number.isInteger(v) && v >= min && v <= max;

let idCourant = null;
let idDerniere = null;   // partie du dernier score affiché (pour y rattacher le nom saisi après coup)
let derniereMemo = null; // dernier score connu, conservé quand le jeu ne donne plus de nouvelles
let courant = { actif: false, derniere: null };
let derniereMaj = 0;
const spectateurs = new Set();

// L'id de la partie n'est jamais diffusé aux spectateurs (il sert à écrire dans les parties).
function publique() {
  return { ...courant };
}

function diffuser() {
  const message = 'event: etat\ndata: ' + JSON.stringify(publique()) + '\n\n';
  for (const res of spectateurs) res.write(message);
}

function valider(c) {
  if (!c || typeof c !== 'object') return { ok: false, erreur: 'corps JSON attendu' };
  if (!ID_VALIDE.test(c.id || '')) return { ok: false, erreur: 'id invalide' };
  if (!entier(c.jetons, -1e9, 1e9)) return { ok: false, erreur: 'jetons invalides' };
  if (!entier(c.temps, 0, 600)) return { ok: false, erreur: 'temps invalide' };
  if (!entier(c.multiplicateur, 1, 20)) return { ok: false, erreur: 'multiplicateur invalide' };
  if (!entier(c.serie, 0, 10000)) return { ok: false, erreur: 'serie invalide' };
  if (!entier(c.effetTours, 0, 100)) return { ok: false, erreur: 'effetTours invalide' };
  if (typeof c.gomme !== 'number' || !(c.gomme >= 0 && c.gomme <= 1)) return { ok: false, erreur: 'gomme invalide' };
  return {
    ok: true,
    id: c.id,
    etat: {
      actif: true,
      jetons: c.jetons,
      temps: c.temps,
      multiplicateur: c.multiplicateur,
      serie: c.serie,
      machine: typeof c.machine === 'string' && MACHINE_VALIDE.test(c.machine) ? c.machine : 'Autre',
      effet: EFFETS.includes(c.effet) ? c.effet : 'Aucun',
      effetTours: c.effetTours,
      gomme: Math.round(c.gomme * 100) / 100,
      derniere: null
    }
  };
}

function mettreAJour(id, etat) {
  idCourant = id;
  courant = etat;
  derniereMaj = Date.now();
  diffuser();
}

// La partie dont l'id est donné vient de se terminer (les envois d'une ancienne partie sont ignorés)
function terminer(id, score, raison, duree) {
  if (id !== idCourant) return;
  derniereMemo = { score, raison, duree: typeof duree === 'number' ? duree : null, nom: null };
  idDerniere = id;
  courant = { actif: false, derniere: derniereMemo };
  idCourant = null;
  diffuser();
}

// Le joueur a saisi son nom après la fin de la partie : on le rattache au dernier score affiché
function nommer(id, nom) {
  if (id !== idDerniere || !derniereMemo || derniereMemo.nom) return;
  derniereMemo = { ...derniereMemo, nom };
  if (!courant.actif) {
    courant = { actif: false, derniere: derniereMemo };
    diffuser();
  }
}

function flux(req, res) {
  if (spectateurs.size >= MAX_SPECTATEURS) return res.status(503).json({ error: 'trop de spectateurs' });
  res.writeHead(200, {
    'Content-Type': 'text/event-stream',
    'Cache-Control': 'no-cache, no-transform',
    Connection: 'keep-alive',
    'X-Accel-Buffering': 'no' // empêche les proxys (nginx...) de retenir le flux
  });
  res.write('retry: 3000\n\n');
  res.write('event: etat\ndata: ' + JSON.stringify(publique()) + '\n\n');
  spectateurs.add(res);
  req.on('close', () => spectateurs.delete(res));
}

// Le jeu ne donne plus de nouvelles (borne éteinte, retour au menu après 60 s) : la partie est considérée finie
setInterval(() => {
  if (courant.actif && Date.now() - derniereMaj > DELAI_INACTIF_MS) {
    courant = { actif: false, derniere: derniereMemo };
    idCourant = null;
    diffuser();
  }
}, Math.min(2000, Math.max(100, DELAI_INACTIF_MS / 4))).unref();

// Message de maintien de connexion pour les proxys
setInterval(() => {
  for (const res of spectateurs) res.write(': ping\n\n');
}, 15000).unref();

module.exports = { valider, mettreAJour, terminer, nommer, flux, etat: publique, spectateurs };
