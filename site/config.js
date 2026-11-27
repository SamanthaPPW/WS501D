// Réglages du jeu modifiables à distance + clé d'administration.

const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

// Valeurs par défaut = celles du jeu (GameSession et Gomme dans Unity)
const DEFAUTS = {
  dureePartie: 180,        // secondes (le jeu prévoit 120 à 300)
  jetonsDepart: 100,
  multiplicateurMax: 5,
  niveau: 'normal',        // facile | normal | difficile : agressivité de la gomme
  couleurGomme: '#FFA6C7', // rose d'origine
  couleurAccent: '#F2CC4E' // doré des jetons dans l'interface
};

const NIVEAUX = ['facile', 'normal', 'difficile'];
const COULEUR = /^#[0-9A-Fa-f]{6}$/;

// Chaque réglage : fonction qui dit si la valeur est acceptable, et le message d'erreur
const REGLES = {
  dureePartie: [(v) => Number.isInteger(v) && v >= 120 && v <= 300, 'dureePartie : entier entre 120 et 300'],
  jetonsDepart: [(v) => Number.isInteger(v) && v >= 10 && v <= 1000, 'jetonsDepart : entier entre 10 et 1000'],
  multiplicateurMax: [(v) => Number.isInteger(v) && v >= 1 && v <= 10, 'multiplicateurMax : entier entre 1 et 10'],
  niveau: [(v) => NIVEAUX.includes(v), 'niveau : facile, normal ou difficile'],
  couleurGomme: [(v) => typeof v === 'string' && COULEUR.test(v), 'couleurGomme : couleur au format #RRGGBB'],
  couleurAccent: [(v) => typeof v === 'string' && COULEUR.test(v), 'couleurAccent : couleur au format #RRGGBB']
};

// Renvoie { ok: true, valeurs } ou { ok: false, erreurs: [...] }. Les clés inconnues sont refusées.
function valider(corps) {
  if (!corps || typeof corps !== 'object' || Array.isArray(corps)) return { ok: false, erreurs: ['corps JSON attendu'] };
  const erreurs = [];
  const valeurs = {};
  for (const [cle, valeur] of Object.entries(corps)) {
    if (!REGLES[cle]) { erreurs.push('réglage inconnu : ' + cle); continue; }
    if (!REGLES[cle][0](valeur)) erreurs.push(REGLES[cle][1]);
    else valeurs[cle] = cle.startsWith('couleur') ? valeur.toUpperCase() : valeur;
  }
  if (Object.keys(valeurs).length === 0 && erreurs.length === 0) erreurs.push('aucun réglage fourni');
  return erreurs.length ? { ok: false, erreurs } : { ok: true, valeurs };
}

function creerGestionnaire(dossier) {
  fs.mkdirSync(dossier, { recursive: true });
  const fichierConfig = path.join(dossier, 'config.json');
  const fichierCle = path.join(dossier, 'admin-key.txt');

  let config = { revision: 0, ...DEFAUTS };
  try {
    const lu = JSON.parse(fs.readFileSync(fichierConfig, 'utf8'));
    const v = valider(Object.fromEntries(Object.entries(lu).filter(([k]) => k !== 'revision')));
    config = { revision: Number.isInteger(lu.revision) ? lu.revision : 0, ...DEFAUTS, ...(v.ok ? v.valeurs : {}) };
  } catch (e) { /* premier lancement : valeurs par défaut */ }

  // Clé admin : variable d'environnement ADMIN_KEY, sinon fichier data/admin-key.txt (créé au premier lancement)
  let cle = process.env.ADMIN_KEY;
  let origine = 'variable ADMIN_KEY';
  if (!cle) {
    try {
      cle = fs.readFileSync(fichierCle, 'utf8').trim();
    } catch (e) {
      cle = crypto.randomBytes(12).toString('hex');
      fs.writeFileSync(fichierCle, cle + '\n');
    }
    origine = fichierCle;
  }

  function sauver() {
    const tmp = fichierConfig + '.tmp';
    fs.writeFileSync(tmp, JSON.stringify(config, null, 2));
    fs.renameSync(tmp, fichierConfig);
  }

  return {
    origineCle: origine,
    cle,
    lire: () => ({ ...config }),
    modifier(valeurs) {
      const avant = JSON.stringify({ ...config, revision: 0 });
      config = { ...config, ...valeurs };
      if (JSON.stringify({ ...config, revision: 0 }) !== avant) config.revision += 1; // seulement si quelque chose change
      sauver();
      return { ...config };
    },
    reinitialiser() {
      config = { revision: config.revision + 1, ...DEFAUTS };
      sauver();
      return { ...config };
    },
    cleValide(proposee) {
      if (typeof proposee !== 'string') return false;
      const a = Buffer.from(proposee);
      const b = Buffer.from(cle);
      return a.length === b.length && crypto.timingSafeEqual(a, b);
    }
  };
}

module.exports = { creerGestionnaire, valider, DEFAUTS };
