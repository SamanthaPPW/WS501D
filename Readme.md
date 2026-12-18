# Casi-NO!

> Ne jouez pas, vous allez perdre.

Casi-NO! est un jeu d'arcade pour la borne MMI (Anatidae) : un casino où la maison a engagé une **gomme**.
Tu as 3 minutes et 100 jetons, et elle fait tout pour effacer tes cartes, tes symboles ou tes bonus.
Une **pichenette** au bon moment l'en empêche, mais l'énerve.

Par Sam, Tristan et Ethan (2026). Fait avec Unity **6000.3.25f1**, build WebGL, 1 joueur.

- **Machine à sous** : choisis une cible, puis arrête les rouleaux un par un dessus.
- **La roue de la fortune** : 46 cases (5 couleurs x 8 + 6 SPÉCIALES). 7 secondes pour miser sur une ou plusieurs couleurs (x5,4) ou sur SPÉCIALE (x7,2), puis la roue ralentit et s'arrête devant la flèche de droite. Une case SPÉCIALE rembourse les mises et tire un BONUS ou un MALUS pour le tour suivant, sur la roue seulement. Réglages : `Assets/Resources/Roue/roue.json`.
- **Blackjack** : approche 21 sans dépasser, pendant que la gomme surveille tes cartes.

Pas assez de jetons ? On joue à crédit, et le solde devient négatif (une partie endettée n'entre pas au classement des meilleurs).
À la première arrivée sur chaque jeu, un court tutoriel (la bande « TUTO ») explique les règles ; le chrono est en pause pendant ce temps.

## Commandes

| Borne | Clavier | Action |
|---|---|---|
| Joystick | W A S D | choisir (machine, mise, cible, avantages) |
| B1 | F | valider, jouer |
| B2 | G | retour, rester, encaisser |
| B3 | H | pichenette (quand la gomme tremble et rougit) |
| Bouton blanc, maintenu 1,5 s | Échap | quitter vers le menu de la borne |

Sans rien toucher : démonstration après 20 s, retour au menu de la borne après 60 s.

## Ouvrir le projet

1. Installer Unity **6000.3.25f1** avec le module **WebGL Build Support**.
2. Ouvrir ce dossier dans Unity Hub.
3. Ouvrir `Assets/Scenes/Casino.unity` (le hub) et lancer Play.

## Structure

| Dossier | Contenu |
|---|---|
| `Assets/Scenes` | les 4 scènes : `Casino` (hub), `Slot`, `Roulette`, `Blackjack` |
| `Assets/Scripts` | hub, caméra, musique, lien avec le site |
| `Assets/Scripts/Gameplay` | les 3 jeux, la gomme, la partie (`Partie`, `GameSession`), les tutoriels |
| `Assets/Editor` | générateurs de scènes, outils de la borne et de la créa |
| `Assets/Art` | images, sons et musique de la créa |
| `Assets/gomme~` | fichiers originaux de la gomme (ignorés par Unity) |
| `Assets/Anatidae` | le toolkit de la borne : scores, bouton blanc, proxy |
| `Assets/WebGLTemplates/RageCasino` | page web du build, `info.json` (fiche du jeu), `thumbnail.png`, `config.json` |
| `site` | le site des scores et des statistiques (Node.js), indépendant d'Unity |
| `Docs` | documentation |

**Les scènes sont générées.** Une modification faite à la main dans une scène est perdue à la prochaine génération :
changer plutôt le générateur dans `Assets/Editor`, puis relancer `Tools > Construire la scène ...`.

## Faire le build

Dans Unity : **`Tools > Borne > Construire le build WebGL (Builds/CasiNO)`**. Les réglages sont appliqués tout seuls.

Pour l'essayer, passer par un serveur web (double-cliquer sur `index.html` ne suffit pas), par exemple
[Anatidae Arcade](https://github.com/XariusExcl/anatidae-arcade) en local.

## Déployer sur la borne

1. Copier le dossier `Builds/CasiNO` dans le dossier `public/` d'Anatidae Arcade.
   Il doit s'appeler exactement **`CasiNO`** : c'est le nom sous lequel les scores sont enregistrés.
2. **Mise à jour d'une version déjà installée** : remplacer les fichiers, mais **garder `public/CasiNO/data.json`**,
   qui contient les meilleurs scores de la borne.
3. Régler l'adresse et la clé du site dans `public/CasiNO/config.json` : voir [Docs/CONFIG_SITE.md](Docs/CONFIG_SITE.md).
   À refaire après chaque mise à jour.
4. Vérifier que l'accélération graphique de Firefox est active (page `about:support`, ligne « Compositing » : WebRender,
   sans la mention « Software »). Sans elle, le jeu est injouable.

## Documentation

- [Adresse et clé du site](Docs/CONFIG_SITE.md)
- [Ajouter des visuels et des sons](Assets/Art/LISEZMOI.md) (pour la créa)
- [Le site : scores, statistiques, réglages](site/README.md)
- [Rapport d'analyse du projet](Docs/Rapport_Analyse.md)
- Statistiques de fin de partie : en tête de [GameSession.cs](Assets/Scripts/Gameplay/GameSession.cs)

## Toolkit d'origine

Le projet est construit sur le [toolkit Anatidae](https://github.com/XariusExcl/anatidae-toolkit) : son README explique les entrées,
les scores et le proxy de la borne. La borne elle-même fait tourner [Anatidae Arcade](https://github.com/XariusExcl/anatidae-arcade).
