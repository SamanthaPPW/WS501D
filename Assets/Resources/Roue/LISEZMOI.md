# Réglages de la roue (`roue.json`)

Modifier `roue.json` puis relancer le jeu : rien à coder. Fichier lu par `Assets/Scripts/Gameplay/ConfigRoue.cs`.

## La roue
46 cases de même taille : **5 couleurs x 8 cases + 6 cases SPÉCIALES**.

- `couleurs` : nom et couleur (hex) des couleurs. Le jeu colore lui-même les cases blanches de l'image de la roue.
- `speciale` : nom et couleur de fond des cases SPÉCIALES (leur visuel : `Assets/Art/Roue/speciale.png`).
- `ordre` : les 46 cases, **dans le sens horaire, la 1re case commence en haut** (midi). Règles :
  jamais deux cases de la même couleur côte à côte, une SPÉCIALE environ toutes les 7 à 8 cases.
  Le jeu prévient (console) si deux voisines ont la même couleur.

## Chances et gains
- Chance d'un pari = son nombre de cases / 46. Couleur : 8/46 (17,4 %). SPÉCIALE : 6/46 (13 %).
- Gain (mise comprise) = `rendement` / chance, arrondi au dixième inférieur :
  **couleur x5,4**, **SPÉCIALE x7,2** (avec `rendement` = 0.95 : la maison garde 5 %).
- Seul le gain net est multiplié par la série de victoires (x2, x3...), comme dans les autres jeux.

## Case SPÉCIALE
Quand la roue s'arrête dessus : **toutes les mises du tour sont remboursées** (une mise sur SPÉCIALE est payée
x7,2 ; une mise effacée par la gomme reste perdue), puis un effet est tiré au hasard : BONUS (chance `chanceBonus`)
ou MALUS. Il n'agit que sur la roue, au tour suivant (sauf les jetons offerts, donnés tout de suite).

| Effet | Liste | Ce qu'il fait |
|---|---|---|
| `GainDouble` | `bonus` | gains x2 au tour suivant |
| `GommeBloquee` | `bonus` | pas de gomme au tour suivant |
| `JetonsOfferts` | `bonus` | +`jetonsBonus` jetons |
| `TempsEnPlus` | `bonus` | +`secondesBonus` s pour miser au tour suivant |
| `GommeDouble` | `malus` | la gomme agit deux fois au tour suivant |
| `TempsReduit` | `malus` | -`secondesMalus` s pour miser au tour suivant (jamais moins de 3 s) |
| `GainMoitie` | `malus` | gains ÷2 au tour suivant |

Pour retirer un effet : l'enlever de sa liste. Pour qu'un effet sorte plus souvent : l'écrire deux fois.

## Le reste
- `secondesMise` : temps pour miser. `valeursJeton` : valeur d'un appui (Haut / Bas). `miseMaxParTour` : plafond par tour.
- `vitesseTour`, `dureeRalentiMin` / `Max`, `dureeZoom`, `dureeResultat` : rythme de la roue.
- `chanceGomme` : chance qu'elle attaque à chaque tour misé (0 à 1). Elle repeint toute une couleur
  (ses 8 cases) en une autre, jamais les SPÉCIALES.
- Image de la roue : `decalageImage` (degrés) si ses cases ne commencent pas en haut ; `rayonCasesInterieur` /
  `rayonCasesExterieur` : où commencent et finissent les cases, en fraction du rayon de l'image.
