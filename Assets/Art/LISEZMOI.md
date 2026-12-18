# Visuels et sons de Casi-NO! : mode d'emploi pour la créa

**Le principe : on dépose un fichier au bon endroit, avec le bon nom, et il apparaît dans le jeu.** Rien à brancher, rien à coder.
Tant qu'un fichier manque, le jeu garde sa forme provisoire. On peut donc livrer dans n'importe quel ordre, même un seul fichier.

## En 3 étapes

1. Déposer le fichier dans le dossier indiqué plus bas, avec **exactement** le nom indiqué.
2. Revenir dans Unity et attendre la fin de l'import.
3. `Tools > Art > Vérifier les visuels` : la Console liste ce qui est présent, ce qui manque et les fichiers mal nommés.

Pour remplacer un visuel : écraser le fichier, en gardant le même nom.

## Règles pour toutes les images

- **PNG à fond transparent** (JPG accepté pour les fonds plein écran).
- **Largeur et hauteur multiples de 4** (ex. 440 x 580) : sinon l'image pèse 4 fois plus lourd, et la borne n'a pas de carte graphique.
- Les tailles sont conseillées : respecter surtout les **proportions**.
- Majuscules et accents sont tolérés (`Agacée.png` = `agacee.png`).
- Décors : 2048 px maximum. Le reste : 1024 px maximum. Au-delà, Unity réduit tout seul.

## Gomme (`Gomme/`)

La gomme des trois jeux. **440 x 580**, de face, pieds tout en bas de l'image, **même cadrage sur toutes les poses** (sinon elle saute d'une pose à l'autre).

Commencer par `normale.png` : sans elle (ou `calme.png`), les autres poses ne s'affichent pas.

| Fichier | Quand |
|---|---|
| `normale.png` | au repos |
| `alerte.png` | elle va attaquer (le jeu la fait trembler et rougir) |
| `frappe.png` | elle efface |
| `aie.png` | elle reçoit une pichenette (le jeu la fait tourner) |
| `calme.png` | blackjack : humeur 1, sourire narquois |
| `agacee.png` | blackjack : humeur 2 |
| `enervee.png` | blackjack : humeur 3 |
| `furieuse.png` | blackjack : humeur 4, juste avant l'explosion |

### Animations (`Gomme/Animations/`)

> **Les images actuelles viennent de vos vidéos** (fond noir) : le jeu montre donc la gomme dans un cadre doré.
> Pour enlever le cadre : remplacer **toutes** les images d'un dossier par des PNG à fond transparent. C'est détecté tout seul, d'après la première image de `calme/`.

Si les animations existent, elles remplacent les poses fixes ci-dessus, sauf pour les moments qui n'ont pas d'animation (aujourd'hui : `alerte.png` et `frappe.png`).

Pour remplacer une animation : **vider le dossier d'abord**, puis déposer les nouvelles images (sinon les anciennes en trop restent à la fin).

Un dossier par animation, rempli d'images numérotées : `calme/001.png`, `calme/002.png`... **12 images par seconde**, 440 x 580, 24 images maximum par animation.

| Dossier | Quand |
|---|---|
| `calme/`, `agacee/`, `enervee/`, `furieuse/` | boucles de repos, une par humeur |
| `montee/` | de calme à énervée, d'un coup |
| `montee_agacee/` | de calme à agacée |
| `montee_enervee/` | d'agacée à énervée |
| `retour/` | d'énervée à calme |
| `retour_agacee/` | d'agacée à calme |
| `attaque/` | elle efface |
| `pichenette/` | elle reçoit une pichenette |

## Effets (`Effets/`)

Images numérotées à fond transparent, 12 par seconde, jouées une fois.

| Dossier | Taille | Quand |
|---|---|---|
| `etoile/` | 320 x 320 | impact, quand la gomme efface ou reçoit une pichenette |
| `pichenette/` | 480 x 360 | la main du joueur, quand il contre la gomme |

## Croupier (`Croupier/`)

Le croupier du blackjack, en buste derrière la table. **600 x 480**, même cadrage partout.

`repos.png` est **obligatoire** : il sert aussi pour tous les gestes sans image.

| Fichier | Geste |
|---|---|
| `repos.png` | il attend |
| `saluer.png` | arrivée du joueur |
| `inviter.png` | mains ouvertes, "faites vos jeux" |
| `distribuer.png` | il donne les cartes |
| `atontour.png` | il désigne le joueur |
| `jouer.png` | il tire ses cartes |
| `refuser.png` | non de la tête |
| `stop.png` | main levée, temps écoulé |
| `paie.png` | le joueur gagne, il est déçu |
| `ramasse.png` | le joueur perd, il est content |
| `egalite.png` | il hausse les épaules |
| `bust.png` | le joueur dépasse 21, main sur le front |
| `blackjack.png` | stupéfait |

## Cartes (`Cartes/`)

| Fichier | Taille | Remarque |
|---|---|---|
| `dos.png` | 320 x 448 | dos de toutes les cartes |
| `face.png` | 320 x 448 | **fond** de carte seulement : le jeu écrit la valeur et le symbole dessus. Garder le centre clair et vide. Le jeu le teinte pour les cartes spéciales. |

## Jetons (`Jetons/`)

| Fichier | Taille | Remarque |
|---|---|---|
| `jeton.png` | 128 x 128 | jetons qui volent. Dessiner **en blanc et gris clair** : le jeu le colore (noir, vert, bleu, rouge, blanc). Les piles posées restent en 3D. |

## Symboles de la machine à sous (`Symboles/`)

**256 x 128**, lisibles en tout petit, sur fond clair.

`sept.png`, `bar.png`, `cloche.png`, `cerise.png`, `citron.png`, et `efface.png` (le symbole effacé par la gomme).

## Décors (`Decors/`)

| Fichier | Taille | Où |
|---|---|---|
| `facade.png` ou `.jpg` | 1920 x 1080 | façade derrière le hub (déjà livrée). Les portes au centre : la caméra y entre. |
| `salle.png` | 1920 x 600 | mur du fond de la salle |
| `machine_slot.png` | 600 x 900 | la machine à sous, vue dans la salle (avec son nom) |
| `machine_roulette.png` | 600 x 900 | la roue, vue dans la salle (avec son nom) |
| `machine_blackjack.png` | 600 x 900 | la table de blackjack, vue dans la salle (avec son nom) |
| `fond_slot.png` | 1920 x 1080 | fond du jeu de la machine à sous |
| `fond_roulette.png` | 1920 x 1080 | fond du jeu de la roue |
| `fond_blackjack.png` | 1920 x 1080 | fond du jeu de blackjack |
| `machine.png` | 1128 x 936 | corps de la machine à sous. Les rouleaux recouvrent le centre ; mettre le titre "MACHINE À SOUS" en haut. |
| `plateau_roue.png` | 1024 x 1024 | panneau derrière la roue (la roue elle-même est dessinée par le jeu) |
| `table_blackjack.png` | 1400 x 976 | la table vue de dessus, feutre et bord. Le jeu assombrit les bords. |

Les fonds : sombres et peu contrastés, des textes passent par-dessus.

## La roue (`Roue/`)

| Fichier | Taille | Remarque |
|---|---|---|
| `roue.png` | 1024 x 1024 | la roue vue de face, **46 cases égales et BLANCHES** (le jeu les colore), bords et séparations dessinés. **La 1re case commence en haut (midi)** et l'ordre va dans le sens horaire. Cercle centré, qui touche les bords de l'image. Le moyeu et le bord gardent leurs couleurs (seul l'anneau des cases est coloré). |
| `speciale.png` | 128 x 128 | le visuel posé sur chacune des 4 cases SPÉCIALES (fond transparent, haut de l'image = vers l'extérieur de la roue) |
| `fleche.png` | 256 x 128 | la fine flèche fixe à droite de la roue, **pointe à gauche** (vers la roue), au bord gauche de l'image |

Les cases colorées commencent à 24 % et finissent à 93 % du rayon de l'image : si la roue dessinée est différente,
régler `rayonCasesInterieur` / `rayonCasesExterieur` (et `decalageImage`) dans `Assets/Resources/Roue/roue.json`.
Rien n'est écrit dans les cases : les gains sont sur le banc de mise.

## Tutoriels (`Tuto/`)

Le tuto s'affiche **en bas de l'écran, comme une boîte de dialogue** : la bande pleine largeur collée au bas
(250 px de haut sur 1080), le titre « TUTO ... » posé sur son bord haut à gauche, le perso en bas à droite.
Le jeu reste visible au-dessus.

Une image complète par jeu, comme `roulette.png` (titre + bande orange contour noir + perso à droite).
**Le jeu la découpe en trois morceaux** (titre, bande étirée sur toute la largeur, perso) : garder la même
disposition que `roulette.png`. Format conseillé : **2048 x 704** (multiple de 4).

| Fichier | Où |
|---|---|
| `slot.png` | TUTO MACHINE À SOUS |
| `roulette.png` | TUTO ROUE (livré en 4010 x 1381 : à réexporter en 2048 x 704) |
| `blackjack.png` | TUTO BLACKJACK |
| `perso_slot.png`, `perso_roulette.png`, `perso_blackjack.png` | *facultatif* : le perso seul (fond transparent, environ 300 x 400), à la place du perso découpé |

La bande est étirée en largeur : éviter les motifs qui se déforment (cercles). Le texte est écrit par le jeu, en noir.
Sans image, le jeu dessine une bande orange et un perso provisoires. Les textes des écrans sont dans
`Assets/Resources/Tuto/tutos.json` (2 lignes au plus par écran : un texte trop long est découpé tout seul).
Si la mise en page d'une nouvelle image diffère, les zones de découpe sont en haut de `TutoBande.cs` (`coupeTitre`,
`coupeBande`, `coupePerso`).

## Interface (`UI/`)

| Fichier | Taille | Où |
|---|---|---|
| `titre.png` | 1400 x 400 | logo CASI-NO!, dans la démonstration (après 20 s sans jouer) |
| `qrcode.png` | 1024 x 1024 | QR code du site : sur la façade du hub (en bas à droite, au-dessus du panneau B1) et, en plus petit, sous le score de l'écran de fin. Le jeu ajoute le cadre et le texte. |

Le QR code doit rester **scannable par un téléphone devant la borne** :

- **carré, noir sur blanc**, sans logo au milieu, sans couleur, sans transparence ;
- **garder la marge blanche** autour du code (4 carrés de large, comme le générateur la donne) ;
- carrés bien nets : l'exporter au plus grand (1024 x 1024 ; 512 x 512 minimum), sans flou ni lissage. Le jeu l'importe sans filtre ni compression ;
- pour changer l'adresse : regénérer l'image et écraser `qrcode.png`, puis le **scanner sur l'écran de la borne** avant de livrer.

Sans ce fichier, le hub et l'écran de fin n'affichent pas de QR code.

## Sons (`Sons/`)

WAV, OGG ou MP3, courts (moins de 2 secondes) :

| Fichier | Quand |
|---|---|
| `Alerte` | la gomme va attaquer (**le plus important** : le joueur réagit à l'oreille) |
| `Efface` | elle efface |
| `Pichenette` | pichenette réussie |
| `Rire` | elle rit après avoir effacé |
| `Grimace` | elle souffre après une pichenette |
| `Grogne` | elle monte d'une humeur |
| `Explosion` | sa grosse attaque au blackjack |
| `Clac` | carte, jeton, rouleau |
| `Claque` | un titre qui claque à l'écran |
| `Gain` | gain |
| `Perte` | perte |
| `Fanfare` | gros gain, blackjack |
| `Bust` | le joueur dépasse 21 |
| `Egalite` | égalité |
| `Refus` | action impossible |

## Musique (`Musique/`)

`ambiance.ogg` (ou .mp3, .wav) : **une seule piste, qui boucle sans coupure**. Elle joue du hub jusqu'à la fin de la partie, et peut être accélérée par le jeu (elle devient alors plus aiguë). Sans fichier, un rythme provisoire joue pendant les parties.

---

*Pour les devs : `Art.cs` (lecture), `HabillageArt.cs` (décors), `Musique.cs` (musique, `Musique.Vitesse()`), `ArtEditor.cs` (liste des fichiers et menus). `Tools > Art > Poser des images de test` met un damier à la place de chaque image manquante, pour voir où elle apparaît ; `Retirer les images de test` avant de commiter.*
