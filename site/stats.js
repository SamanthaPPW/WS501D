// Calculs des statistiques : mois (fuseau de la borne), résumés, tops, export CSV.
// Aucune dépendance au serveur : ce sont des fonctions qui prennent la liste des parties.

const FUSEAU = process.env.FUSEAU || 'Europe/Paris';
const NB_MOIS = 12;                       // durée de conservation des parties
const DELAI_ABANDON_MS = 5 * 60 * 1000;   // une partie sans fin depuis 5 min est considérée abandonnée

const formatMois = new Intl.DateTimeFormat('en-CA', { timeZone: FUSEAU, year: 'numeric', month: '2-digit' });

// "2026-12" : le mois d'une date, vu depuis le fuseau de la borne (et non celui du serveur)
function moisDe(date) {
  const parts = formatMois.formatToParts(new Date(date));
  return parts.find((p) => p.type === 'year').value + '-' + parts.find((p) => p.type === 'month').value;
}

const cle = (annee, mois) => annee + '-' + String(mois).padStart(2, '0');

// Les 12 mois conservés, du plus récent (mois en cours) au plus ancien
function moisFenetre(maintenant = new Date()) {
  let [annee, mois] = moisDe(maintenant).split('-').map(Number);
  const liste = [];
  for (let i = 0; i < NB_MOIS; i++) {
    liste.push(cle(annee, mois));
    mois--;
    if (mois === 0) { mois = 12; annee--; }
  }
  return liste;
}

function moisSuivant(m) {
  let [annee, mois] = m.split('-').map(Number);
  mois++;
  if (mois === 13) { mois = 1; annee++; }
  return cle(annee, mois);
}

function statut(p, maintenant) {
  if (p.fin) return 'terminee';
  return maintenant - Date.parse(p.debut) < DELAI_ABANDON_MS ? 'en cours' : 'abandonnee';
}

const moyenne = (xs) => (xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : 0);
const minimum = (xs) => xs.reduce((m, x) => Math.min(m, x), Infinity);
const maximum = (xs) => xs.reduce((m, x) => Math.max(m, x), -Infinity);

// Les 7 chiffres généraux d'un ensemble de parties
function resume(liste, maintenant = Date.now()) {
  const terminees = liste.filter((p) => p.fin && typeof p.score === 'number');
  const sansFin = liste.filter((p) => !p.fin);
  const enCours = sansFin.filter((p) => statut(p, maintenant) === 'en cours').length;
  const scores = terminees.map((p) => p.score);
  return {
    lancees: liste.length,
    terminees: terminees.length,
    abandonnees: sansFin.length - enCours,
    enCours,
    dureeMoyenne: Math.round(moyenne(terminees.map((p) => p.duree || 0)) * 10) / 10,
    scoreMoyen: Math.round(moyenne(scores)),
    meilleurScore: scores.length ? maximum(scores) : null,
    pireScore: scores.length ? minimum(scores) : null,
  };
}

// n meilleures ("meilleurs") ou n pires ("pires") parties terminées ; à score égal, la plus ancienne d'abord
function top(liste, n, sens) {
  const coef = sens === 'pires' ? 1 : -1;
  return liste
    .filter((p) => p.fin && typeof p.score === 'number')
    .sort((a, b) => coef * (a.score - b.score) || a.fin.localeCompare(b.fin))
    .slice(0, n)
    .map((p) => ({ nom: p.nom || '---', score: p.score, duree: p.duree, date: p.fin }));
}

// Regroupe les parties par mois (une seule passe)
function grouper(parties) {
  const groupes = new Map();
  for (const p of parties) {
    const m = moisDe(p.debut);
    if (!groupes.has(m)) groupes.set(m, []);
    groupes.get(m).push(p);
  }
  return groupes;
}

// Ligne de journal : une partie, quel que soit son état
function ligneJournal(p, maintenant) {
  return { debut: p.debut, fin: p.fin, duree: p.duree, score: p.score, nom: p.nom || null, raison: p.raison, statut: statut(p, maintenant) };
}

// ---------- Export CSV (séparateur ";" et BOM : s'ouvre directement dans Excel en français) ----------

const ENTETE_CSV = ['Mois', 'Parties lancées', 'Parties terminées', 'Parties abandonnées', 'Durée moyenne (s)', 'Score moyen', 'Meilleur score', 'Pire score'];

function ligneCsv(m, r) {
  return [m, r.lancees, r.terminees, r.abandonnees, r.dureeMoyenne, r.scoreMoyen, r.meilleurScore === null ? '' : r.meilleurScore, r.pireScore === null ? '' : r.pireScore];
}

function csv(lignes) {
  return '﻿' + [ENTETE_CSV, ...lignes].map((l) => l.join(';')).join('\r\n') + '\r\n';
}

module.exports = { FUSEAU, NB_MOIS, DELAI_ABANDON_MS, moisDe, moisFenetre, moisSuivant, statut, resume, top, grouper, ligneJournal, ligneCsv, csv };
