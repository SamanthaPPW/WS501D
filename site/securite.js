// Protections pour un site hébergé sur Internet : clé du jeu et limitation du nombre de requêtes.

const crypto = require('crypto');

// Comparaison de secrets sans fuite d'information sur leur longueur ni leur contenu
function memeSecret(a, b) {
  if (typeof a !== 'string' || typeof b !== 'string') return false;
  const ha = crypto.createHash('sha256').update(a).digest();
  const hb = crypto.createHash('sha256').update(b).digest();
  return crypto.timingSafeEqual(ha, hb);
}

// Clé du jeu : le jeu l'envoie dans le champ "cle" de chaque envoi (parties, état en direct).
// Si GAME_KEY n'est pas définie, les envois sont ouverts (pratique en local, déconseillé en ligne).
function creerCleJeu(cle) {
  return {
    active: Boolean(cle),
    middleware(req, res, next) {
      if (!cle) return next();
      if (!memeSecret(req.body && req.body.cle, cle)) return res.status(401).json({ error: 'clé du jeu invalide' });
      next();
    }
  };
}

// Limite le nombre de requêtes par adresse IP sur une fenêtre de temps
function limiteur(max, fenetreMs) {
  const compteurs = new Map();
  const nettoyage = setInterval(() => {
    const maintenant = Date.now();
    for (const [ip, c] of compteurs) if (c.fin < maintenant) compteurs.delete(ip);
  }, fenetreMs);
  nettoyage.unref();

  return (req, res, next) => {
    const maintenant = Date.now();
    let c = compteurs.get(req.ip);
    if (!c || c.fin < maintenant) {
      c = { n: 0, fin: maintenant + fenetreMs };
      compteurs.set(req.ip, c);
    }
    c.n += 1;
    if (c.n > max) {
      res.set('Retry-After', String(Math.ceil((c.fin - maintenant) / 1000)));
      return res.status(429).json({ error: 'trop de requêtes, réessayez plus tard' });
    }
    next();
  };
}

// Compte les échecs de saisie de la clé admin par IP : au-delà de "max" en "fenetreMs", l'accès est bloqué
function compteurEchecs(max, fenetreMs) {
  const echecs = new Map();
  return {
    bloque(ip) {
      const e = echecs.get(ip);
      if (!e) return false;
      if (e.fin < Date.now()) { echecs.delete(ip); return false; }
      return e.n >= max;
    },
    noter(ip) {
      const maintenant = Date.now();
      const e = echecs.get(ip);
      if (!e || e.fin < maintenant) echecs.set(ip, { n: 1, fin: maintenant + fenetreMs });
      else e.n += 1;
    }
  };
}

module.exports = { creerCleJeu, limiteur, compteurEchecs, memeSecret };
