// Site du jeu : reçoit les parties envoyées par le jeu Unity, affiche classement et statistiques.
// Lancer : npm install puis npm start  (http://localhost:4000)

const express = require('express');
const fs = require('fs');
const path = require('path');
const { creerGestionnaire, valider } = require('./config');
const live = require('./live');
const st = require('./stats');
const { creerCleJeu, limiteur, compteurEchecs } = require('./securite');

const PORT = process.env.PORT || 4000;
const DATA_FILE = process.env.DATA_FILE || path.join(__dirname, 'data', 'parties.json');

// ---------- Stockage (fichier JSON, écriture atomique) ----------

fs.mkdirSync(path.dirname(DATA_FILE), { recursive: true });
let parties = [];
try {
  parties = JSON.parse(fs.readFileSync(DATA_FILE, 'utf8'));
} catch (e) {
  parties = [];
}

function sauver() {
  const tmp = DATA_FILE + '.tmp';
  fs.writeFileSync(tmp, JSON.stringify(parties, null, 2));
  fs.renameSync(tmp, DATA_FILE);
}

const trouver = (id) => parties.find((p) => p.id === id);

// Conservation : seuls les 12 derniers mois (mois en cours compris) sont gardés, les parties plus anciennes sont
// supprimées définitivement. L'utilisateur peut télécharger les chiffres d'un mois (CSV) avant qu'il disparaisse.
function purger() {
  const plusAncien = st.moisFenetre().slice(-1)[0];
  const avant = parties.length;
  parties = parties.filter((p) => st.moisDe(p.debut) >= plusAncien);
  if (parties.length !== avant) {
    sauver();
    console.log(`Purge : ${avant - parties.length} partie(s) de plus de ${st.NB_MOIS} mois supprimée(s).`);
  }
}
purger();
setInterval(purger, 60 * 60 * 1000).unref();

const reglages = creerGestionnaire(path.dirname(DATA_FILE));

// ---------- Validation ----------

const ID_VALIDE = /^[A-Za-z0-9-]{8,64}$/;
const RAISONS = ['temps', 'ruine'];

// Le score peut être négatif : le jeu autorise la dette (seule la borne Anatidae refuse les scores négatifs)
function entierRelatif(v, max) {
  return Number.isInteger(v) && Math.abs(v) <= max;
}

// Nom à 3 caractères : lettres, chiffres, _ ou ♥ (comme la saisie Anatidae)
function nomValide(nom) {
  return typeof nom === 'string' && /^[A-Z0-9_♥]{3}$/u.test(nom);
}

// ---------- Serveur ----------

const app = express();
// Derrière un hébergeur (Render, Railway, nginx...), l'IP réelle du visiteur vient de l'en-tête du proxy
if (process.env.TRUST_PROXY) app.set('trust proxy', 1);

const cleJeu = creerCleJeu(process.env.GAME_KEY);
const exigerCleJeu = cleJeu.middleware;
const echecsAdmin = compteurEchecs(10, 60 * 1000); // 10 mauvaises clés admin par minute et par IP
app.use(express.json({ limit: '10kb' }));

// Le jeu peut tourner sur une autre origine (borne) : on autorise les appels de n'importe où.
app.use((req, res, next) => {
  res.set('Access-Control-Allow-Origin', '*');
  res.set('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
  res.set('Access-Control-Allow-Headers', 'Content-Type, X-Admin-Key');
  if (req.method === 'OPTIONS') return res.sendStatus(204);
  next();
});

// Limite les envois : 300 requêtes POST par minute et par adresse IP (le jeu en envoie environ 70)
const limiteEcritures = limiteur(300, 60 * 1000);
app.use('/api', (req, res, next) => (req.method === 'POST' ? limiteEcritures(req, res, next) : next()));

// 1. Une partie démarre
app.post('/api/parties', exigerCleJeu, (req, res) => {
  const { id } = req.body || {};
  if (!ID_VALIDE.test(id || '')) return res.status(400).json({ error: 'id invalide' });
  purger();
  if (!trouver(id)) {
    parties.push({ id, debut: new Date().toISOString(), fin: null, duree: null, score: null, nom: null, raison: null });
    sauver();
  }
  res.json({ success: true });
});

// 2. Une partie se termine
app.post('/api/parties/:id/fin', exigerCleJeu, (req, res) => {
  const p = trouver(req.params.id);
  if (!p) return res.status(404).json({ error: 'partie inconnue' });
  const { score, duree, raison } = req.body || {};
  if (!entierRelatif(score, 1e9)) return res.status(400).json({ error: 'score invalide' });
  if (typeof duree !== 'number' || !(duree >= 0) || duree > 86400) return res.status(400).json({ error: 'duree invalide' });
  if (!RAISONS.includes(raison)) return res.status(400).json({ error: 'raison invalide' });
  if (p.fin) return res.json({ success: true }); // déjà enregistrée
  p.fin = new Date().toISOString();
  p.score = score;
  p.duree = Math.round(duree * 10) / 10;
  p.raison = raison;
  sauver();
  live.terminer(p.id, score, raison, p.duree);
  res.json({ success: true });
});

// 3. Le joueur a saisi son nom (arrive après la fin de partie)
app.post('/api/parties/:id/nom', exigerCleJeu, (req, res) => {
  const p = trouver(req.params.id);
  if (!p) return res.status(404).json({ error: 'partie inconnue' });
  const { nom } = req.body || {};
  if (!nomValide(nom)) return res.status(400).json({ error: 'nom invalide (3 caractères A-Z, 0-9, _ ou ♥)' });
  if (!p.nom) {
    p.nom = nom;
    sauver();
    live.nommer(p.id, nom);
  }
  res.json({ success: true });
});

// Classement : les meilleures parties terminées
app.get('/api/scores', (req, res) => {
  const limite = Math.min(100, Math.max(1, parseInt(req.query.limit, 10) || 10));
  const liste = parties
    .filter((p) => p.score !== null)
    .sort((a, b) => b.score - a.score || a.fin.localeCompare(b.fin))
    .slice(0, limite)
    .map((p) => ({ nom: p.nom || '---', score: p.score, duree: p.duree, raison: p.raison, date: p.fin }));
  res.json(liste);
});

// ---------- Statistiques ----------

const TAILLE_JOURNAL = 50;

// Accueil : tout ce qui est conservé (les 12 derniers mois)
app.get('/api/stats', (req, res) => {
  const maintenant = Date.now();
  const fenetre = st.moisFenetre(maintenant);
  const groupes = st.grouper(parties);
  const conservees = fenetre.flatMap((m) => groupes.get(m) || []);
  res.json({
    fuseau: st.FUSEAU,
    periode: { de: fenetre[fenetre.length - 1], a: fenetre[0] },
    ...st.resume(conservees, maintenant),
    meilleurs: st.top(conservees, 5, 'meilleurs'),
    pires: st.top(conservees, 5, 'pires'),
    // Parties lancées par mois, du plus ancien au mois en cours
    parMois: fenetre.slice().reverse().map((m) => ({ mois: m, parties: (groupes.get(m) || []).length })),
  });
});

// Détail d'un mois : mêmes chiffres limités à ce mois + journal de toutes les parties (paginé)
app.get('/api/mois', (req, res) => {
  const maintenant = Date.now();
  const fenetre = st.moisFenetre(maintenant);
  const mois = req.query.mois || fenetre[0];
  if (!/^\d{4}-\d{2}$/.test(mois)) return res.status(400).json({ error: 'mois invalide (format AAAA-MM)' });
  if (!fenetre.includes(mois)) return res.status(404).json({ error: 'mois inconnu : seuls les 12 derniers mois sont conservés' });

  const liste = st.grouper(parties).get(mois) || [];
  const journal = liste
    .slice()
    .sort((a, b) => b.debut.localeCompare(a.debut))
    .map((p) => st.ligneJournal(p, maintenant));
  const pages = Math.max(1, Math.ceil(journal.length / TAILLE_JOURNAL));
  const page = Math.min(pages, Math.max(1, parseInt(req.query.page, 10) || 1));

  res.json({
    mois,
    fuseau: st.FUSEAU,
    moisDisponibles: fenetre,
    // Le mois le plus ancien disparaît quand un nouveau mois commence
    suppression: { mois: fenetre[fenetre.length - 1], le: st.moisSuivant(fenetre[0]) + '-01' },
    ...st.resume(liste, maintenant),
    meilleurs: st.top(liste, 5, 'meilleurs'),
    pires: st.top(liste, 5, 'pires'),
    journal: { page, pages, taille: TAILLE_JOURNAL, total: journal.length, lignes: journal.slice((page - 1) * TAILLE_JOURNAL, page * TAILLE_JOURNAL) },
  });
});

// Téléchargement (CSV) des informations générales : un mois (AAAA-MM) ou les 12 mois (tous)
app.get('/api/export', (req, res) => {
  const maintenant = Date.now();
  const fenetre = st.moisFenetre(maintenant);
  const demande = req.query.mois || fenetre[0];
  const groupes = st.grouper(parties);
  let mois;
  let nom;
  if (demande === 'tous') {
    mois = fenetre.slice().reverse();
    nom = `casino-stats-12-mois-jusqu-a-${fenetre[0]}`;
  } else if (/^\d{4}-\d{2}$/.test(demande) && fenetre.includes(demande)) {
    mois = [demande];
    nom = `casino-stats-${demande}`;
  } else {
    return res.status(404).json({ error: 'mois inconnu : seuls les 12 derniers mois sont conservés' });
  }
  const lignes = mois.map((m) => st.ligneCsv(m, st.resume(groupes.get(m) || [], maintenant)));
  res.set('Content-Type', 'text/csv; charset=utf-8');
  res.set('Content-Disposition', `attachment; filename="${nom}.csv"`);
  res.send(st.csv(lignes));
});

// ---------- Réglages du jeu ----------

// Lu par le jeu au démarrage (public, sans secret)
app.get('/api/config', (req, res) => res.json(reglages.lire()));

// Modification : réservée à l'administrateur (en-tête X-Admin-Key)
function exigerAdmin(req, res, next) {
  if (echecsAdmin.bloque(req.ip)) return res.status(429).json({ error: 'trop d\'essais, réessayez dans une minute' });
  if (!reglages.cleValide(req.get('X-Admin-Key'))) {
    echecsAdmin.noter(req.ip);
    return res.status(401).json({ error: 'clé admin invalide' });
  }
  next();
}

app.post('/api/config', exigerAdmin, (req, res) => {
  const v = valider(req.body);
  if (!v.ok) return res.status(400).json({ error: v.erreurs.join(' ; ') });
  res.json(reglages.modifier(v.valeurs));
});

app.post('/api/config/reset', exigerAdmin, (req, res) => res.json(reglages.reinitialiser()));

// Permet à la page admin de vérifier la clé saisie
app.get('/api/admin/verif', exigerAdmin, (req, res) => res.json({ success: true }));

// ---------- Partie en direct ----------

// Le jeu envoie son état environ une fois par seconde
app.post('/api/live', exigerCleJeu, (req, res) => {
  const v = live.valider(req.body);
  if (!v.ok) return res.status(400).json({ error: v.erreur });
  // le plafond du multiplicateur vient des réglages du site (affiché "plafond x5" sur la page en direct)
  live.mettreAJour(v.id, { ...v.etat, plafond: reglages.lire().multiplicateurMax });
  res.json({ success: true });
});

// État actuel (sans connexion permanente) et flux en temps réel pour les spectateurs
app.get('/api/live', (req, res) => res.json(live.etat()));
app.get('/api/live/stream', live.flux);

app.get('/favicon.ico', (req, res) => res.sendStatus(204));
app.use(express.static(path.join(__dirname, 'public')));

if (require.main === module) {
  app.listen(PORT, () => {
    console.log(`Site du jeu : http://localhost:${PORT}`);
    console.log(`Page admin  : http://localhost:${PORT}/admin.html`);
    console.log(`Clé admin   : ${reglages.cle}   (${reglages.origineCle})`);
    console.log(cleJeu.active
      ? 'Clé du jeu  : définie (variable GAME_KEY), les envois du jeu doivent la fournir'
      : 'Clé du jeu  : NON DÉFINIE, les envois du jeu sont ouverts à tous. Définir GAME_KEY avant une mise en ligne.');
  });
}

module.exports = app;
