# Réglages de la roue (`roue.json`)

Modifier `roue.json` puis relancer le jeu : rien à coder. Fichier lu par `Assets/Scripts/Gameplay/ConfigRoue.cs`.

- `couleurs` : 6 couleurs (2 au minimum), dans le sens horaire.
  - `taille` : taille relative du secteur. **Chance de sortir = taille / total des tailles.**
  - `gain` : `0` = calculé tout seul, `rendement / chance` (inversement proportionnel à la taille). Un nombre > 0 force le gain (mise comprise : `3` = la mise rapporte 3 fois).
  - `bonus` : ce qui se passe quand la roue s'arrête sur cette couleur. N'agit **que sur la roue**.
    `Aucun`, `GainDouble`, `GainTriple` (gain de cette couleur x2 / x3), `MiseRemboursee` (mises perdues du tour rendues),
    `GommeBloquee` (pas de gomme au tour suivant), `JetonsBonus` (+`jetonsBonus` jetons si tu as misé), `TempsBonus` (+`secondesBonus` s de mise au tour suivant).
- `rendement` : part des mises rendue en moyenne, hors bonus (0.95 = la maison garde 5 %).
- `secondesMise` : temps pour miser. `valeursJeton` : valeur d'un appui (Haut / Bas). `miseMaxParTour` : plafond par tour.
- `vitesseTour`, `dureeRalentiMin` / `Max`, `dureeZoom`, `dureeResultat` : rythme de la roue (secondes, degrés par seconde).
- `chanceGomme` : chance qu'elle attaque à chaque tour misé (0 à 1).

Avec les valeurs livrées : ROUGE 30 % x3,1 · BLEU 22 % x4,3 · VERT 18 % x5,2 · JAUNE 14 % x6,7 · VIOLET 10 % x9,5 · OR 6 % x15,8.
