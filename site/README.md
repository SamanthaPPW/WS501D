# Site du jeu : scores et statistiques

Site Node.js qui reçoit les parties envoyées par le jeu Unity (borne Anatidae) et affiche :
- **Accueil** : sur les 12 derniers mois, parties lancées / terminées / abandonnées, durée moyenne, score moyen,
  meilleur et pire score, top 5 des meilleurs et des pires scores, graphique des parties par mois,
- **Détail** : les mêmes chiffres pour un mois au choix, le journal de toutes les parties du mois (paginé) et le
  téléchargement en CSV,
- **Partie en direct** et **Réglages** (voir plus bas).

Les scores peuvent être **négatifs** (dettes dans le jeu) : le site les accepte et les affiche en rouge.

## Mois et suppression

Seuls les 12 derniers mois (mois en cours + 11) sont conservés. Au début d'un nouveau mois, le plus ancien est supprimé
définitivement (au démarrage, toutes les heures et à chaque nouvelle partie). La page Détail prévient quand le mois
affiché va disparaître et propose de télécharger le mois (`/api/export?mois=AAAA-MM`) ou les 12 mois
(`/api/export?mois=tous`) en CSV (séparateur `;`, ouvrable dans Excel). Les mois suivent le fuseau `FUSEAU`
(par défaut `Europe/Paris`).

## Lancer le site

Il faut Node.js 18 ou plus.

```
npm install
npm start
```

Puis ouvrir http://localhost:4000. La page se rafraîchit toute seule toutes les 5 secondes.
Au démarrage, le terminal affiche aussi l'adresse de la page de réglages et la **clé admin** (voir plus bas).
Le port se change avec la variable `PORT` (par exemple `PORT=8080 npm start`).

Les parties sont stockées dans `data/parties.json` (créé automatiquement). Supprimer ce fichier remet les compteurs à zéro.

## Interface

Les pages suivent les wireframes (accueil, partie en direct, réglages, versions téléphone) : `public/index.html`,
`public/live.html`, `public/admin.html` et le style commun `public/style.css`. La page Réglages propose 4 réglages
(durée, jetons de départ, multiplicateur maximum, niveau). Les couleurs de la gomme restent prises en charge par le
serveur et le jeu (`couleurGomme`, `couleurAccent`) mais n'ont plus de champ dans l'interface.

## Régler le jeu à distance

Ouvrir http://localhost:4000/admin.html et saisir la clé admin affichée dans le terminal au lancement
(elle est aussi dans `data/admin-key.txt`, créé au premier lancement ; la variable d'environnement `ADMIN_KEY` la remplace).

Réglages disponibles :

| Réglage | Valeurs | Effet dans le jeu |
|---|---|---|
| Durée d'une partie | 120 à 300 s | durée du chrono |
| Jetons de départ | 10 à 1000 | jetons au début de la partie |
| Multiplicateur maximum | 1 à 10 | plafond du multiplicateur de série |
| Niveau de la gomme | facile / normal / difficile | alerte de la gomme plus longue ou plus courte (x1,4 / x1 / x0,75) et attaques moins ou plus fréquentes (-10 % / 0 / +10 %) |
| Couleur de la gomme | #RRGGBB | couleur de la gomme (version en cube ; sans effet sur les sprites) |
| Couleur d'accent | #RRGGBB | couleur des jetons dans l'interface |

Le jeu lit ces réglages à son lancement et à la fin de chaque partie : un changement s'applique donc **à la partie suivante**,
jamais en cours de partie. Si le site est injoignable, le jeu garde ses valeurs d'origine (celles de l'Inspector Unity).
Les réglages sont enregistrés dans `data/config.json`.

## Tester

```
npm test
```

## Brancher le jeu Unity

Le script `Assets/Scripts/SiteStats.cs` envoie trois événements (`Assets/Scripts/GameConfig.cs` lit les réglages) :

| Moment | Appel | Route du site |
|---|---|---|
| Une partie démarre (`GameSession.Awake`) | `SiteStats.DebutPartie()` | `POST /api/parties` |
| La partie se termine (`GameSession.Terminer`) | `SiteStats.FinPartie(score, ruine)` | `POST /api/parties/:id/fin` |
| Le joueur valide son nom (`HighscoreManager.SetHighscore`) | `SiteStats.Nom(nom)` | `POST /api/parties/:id/nom` |

L'adresse du site se règle dans `SiteStats.SiteUrl` (par défaut `http://localhost:4000`).
Quand le site est hébergé ailleurs, mettre son adresse publique. Sur la borne, le jeu WebGL passe par le proxy d'Anatidae
(`AnatidaeProxyWebRequest`) pour joindre le site. Si le site est injoignable, le jeu continue normalement.

Une partie lancée mais jamais terminée (le joueur est parti avec le bouton blanc, ou la borne est revenue au menu
après 60 s sans action) est comptée comme abandonnée au bout de 5 minutes.

## API

| Méthode | Route | Corps | Réponse |
|---|---|---|---|
| POST | `/api/parties` | `{ "id": "..." }` | `{ success: true }` |
| POST | `/api/parties/:id/fin` | `{ "score": 420, "duree": 180.5, "raison": "temps" ou "ruine" }` | `{ success: true }` |
| POST | `/api/parties/:id/nom` | `{ "nom": "ABC" }` (3 caractères A-Z, 0-9, `_` ou `♥`) | `{ success: true }` |
| GET | `/api/scores?limit=10` | | liste `{ nom, score, duree, raison, date }` |
| GET | `/api/stats` | | 12 derniers mois : compteurs, moyennes, meilleur/pire score, `meilleurs` et `pires` (5), `parMois` |
| GET | `/api/mois?mois=AAAA-MM&page=1` | | mêmes chiffres pour un mois + `journal` paginé (50 par page) ; 404 hors des 12 mois |
| GET | `/api/export?mois=AAAA-MM` ou `tous` | | fichier CSV à télécharger |
| GET | `/api/config` | | réglages actuels + `revision` (lu par le jeu) |
| POST | `/api/config` | un ou plusieurs réglages, en-tête `X-Admin-Key` | réglages mis à jour (400 si valeur hors limites, 401 sans clé) |
| POST | `/api/config/reset` | en-tête `X-Admin-Key` | valeurs d'origine rétablies |
| POST | `/api/live` | état de la partie + `cle` (envoyé par le jeu chaque seconde) | `{ success: true }` |
| GET | `/api/live` | | état actuel `{ actif, jetons, temps, multiplicateur, serie, machine, effet, effetTours, gomme, derniere }` |
| GET | `/api/live/stream` | | flux temps réel (Server-Sent Events, événement `etat`) |

Les trois POST du jeu (`/api/parties...` et `/api/live`) exigent le champ `cle` dans le corps quand `GAME_KEY` est défini
(401 sinon). La clé passe dans le corps et non dans un en-tête, car le proxy de la borne ne transmet pas d'en-têtes.

Les erreurs renvoient `{ "error": "..." }` avec le code 400 ou 404.

## Partie en direct (spectateur)

La page `/live.html` montre la partie en cours sur la borne : jetons, temps, multiplicateur, série, machine, effet et
gomme. Le jeu envoie son état chaque seconde ; si le serveur n'a plus de nouvelles pendant 8 s (`LIVE_INACTIF_MS`),
la partie est considérée finie et la page affiche « En attente d'un joueur » avec le dernier score.
C'est de la **lecture seule** : les spectateurs ne peuvent pas agir sur le jeu.

## Mise en ligne

Variables d'environnement à définir chez l'hébergeur :

| Variable | Rôle |
|---|---|
| `ADMIN_KEY` | clé de la page Réglages (sinon générée dans `data/admin-key.txt`, perdue si le disque est éphémère) |
| `GAME_KEY` | clé du jeu, à recopier dans `SiteStats.CleJeu` côté Unity |
| `DATA_FILE` | chemin du fichier des parties, sur un **disque persistant** (le stockage gratuit de beaucoup d'hébergeurs est effacé à chaque redémarrage) |
| `TRUST_PROXY=1` | derrière le proxy de l'hébergeur, pour que la limitation de débit voie la vraie adresse IP |
| `PORT` | fourni par l'hébergeur |

Côté Unity : `SiteStats.SiteUrl` = adresse publique en `https://...`, `SiteStats.CleJeu` = la valeur de `GAME_KEY`.
L'HTTPS est fourni par l'hébergeur. La clé du jeu est lisible dans un build WebGL : c'est une barrière simple contre
les envois au hasard, pas une vraie sécurité. Les envois sont de plus limités en débit et les essais de clé admin
sont bloqués 1 minute après 10 échecs. Si le flux en direct se fige, vérifier que l'hébergeur ne met pas les réponses en mémoire tampon
(le serveur envoie déjà `X-Accel-Buffering: no`).

## Limites actuelles

- Sans `GAME_KEY`, l'envoi des parties est ouvert à tous : toujours la définir une fois en ligne.
- Sans HTTPS, la clé admin circule en clair : à utiliser en réseau local, ou derrière HTTPS une fois hébergé.
- Ne pas commiter le dossier `data/` (il contient la clé admin) : le `.gitignore` fourni l'exclut.
- Stockage dans un fichier JSON, suffisant pour une borne, pas pour un gros trafic.
- Le mode réseau se limite au suivi en direct : on ne peut pas jouer à distance.
