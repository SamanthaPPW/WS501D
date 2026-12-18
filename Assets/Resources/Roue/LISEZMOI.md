# Réglages de la roue (`roue.json`)

Modifier `roue.json` puis relancer le jeu : rien à coder. Fichier lu par `Assets/Scripts/Gameplay/ConfigRoue.cs`.

## La roue
46 cases de même taille : **6 couleurs x 7 cases + 4 cases SPÉCIALES**. On mise sur les couleurs seulement : on ne peut pas miser sur SPÉCIALE.

- `couleurs` : nom et couleur (hex) des couleurs (légèrement atténuées). Le jeu colore lui-même les cases blanches de l'image de la roue. Une couleur = une place du banc de mise (6 places).
- `speciale` : nom et couleur de fond des cases SPÉCIALES (leur visuel : `Assets/Art/Roue/speciale.png`).
- `ordre` : les 46 cases, **dans le sens horaire, la 1re case commence en haut** (midi). Règles :
  jamais deux cases de la même couleur côte à côte, les SPÉCIALES espacées régulièrement (cases 1, 13, 24, 36).
  Le jeu prévient (console) si deux voisines ont la même couleur.

## Chances et gains
- Chance d'une couleur = son nombre de cases / 46 : 7/46 (15,2 %). SPÉCIALE : 4/46 (8,7 %).
- Gain (mise comprise) = `rendement` / chance, arrondi au dixième inférieur :
  **couleur x6,2** (avec `rendement` = 0.95).
- Seul le gain net est multiplié par la série de victoires (x2, x3...), comme dans les autres jeux.

## Case SPÉCIALE
Quand la roue s'arrête dessus : **toutes les mises du tour sont remboursées** (une mise effacée par la gomme
reste perdue), puis un effet est tiré au hasard : BONUS (chance `chanceBonus`) ou MALUS. Il n'agit que sur la roue, au tour suivant (sauf les jetons offerts, donnés tout de suite).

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
  (ses 7 cases) en une autre, jamais les SPÉCIALES.
- Image de la roue : `decalageImage` (degrés) si ses cases ne commencent pas en haut ; `rayonCasesInterieur` /
  `rayonCasesExterieur` : où commencent et finissent les cases, en fraction du rayon de l'image.
