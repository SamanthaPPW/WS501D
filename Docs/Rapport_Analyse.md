# Rapport d'analyse : Rage Casino

> Audit du 27/11/2026, branche `develop` au commit `a35d6d2`, Unity 6000.3.25f1.
> **Aucun fichier du projet n'a été modifié et rien n'a été commité.** Le build et les mesures ont été faits sur une copie temporaire, hors du dépôt.
> Les graphismes sont provisoires : l'esthétique n'est pas jugée. On parle de lisibilité seulement quand elle gêne le jeu sur la borne.
> Le jeu est en cours de développement : « absent » ou « incomplet » décrit un état d'avancement, pas un échec.

## Niveaux de preuve

Chaque affirmation chiffrée porte une étiquette.

| Étiquette | Sens |
|---|---|
| **[CODE]** | Lu dans le code ou dans les fichiers du projet (fichier:ligne donné). |
| **[MESURÉ]** | Mesuré sur un vrai build WebGL, dans Chrome, sur cette machine. |
| **[SIMULÉ]** | Résultat d'une simulation Monte-Carlo qui reproduit les règles du code. Le comportement du joueur y est une **hypothèse**. |
| **[ESTIMÉ]** | Ordre de grandeur raisonné, **non mesuré**. |
| **[NON VÉRIFIABLE]** | Dépend de la borne, du serveur Anatidae ou d'informations absentes du dépôt. |

Machine de mesure : Ryzen 7 7435HS, RTX 4060 Laptop, 16 Go de RAM, Windows 11, Chrome stable piloté par Playwright. Elle est nettement plus puissante que ce qu'on peut supposer pour une borne. La configuration réelle de la borne n'est pas connue **[NON VÉRIFIABLE]**.

---

## Sommaire

1. [Analyse complète](#1-analyse-complète)
2. [Performance](#2-performance)
3. [Gameplay](#3-gameplay)
4. [Conformité au cahier des charges](#4-conformité-au-cahier-des-charges)
5. [Jouabilité sur la borne](#5-jouabilité-sur-la-borne)
6. [Synthèse : les 10 actions prioritaires](#6-synthèse--les-10-actions-prioritaires)
7. [Annexe : méthode et fichiers d'audit](#annexe--méthode-et-fichiers-daudit)

---

## 1. Analyse complète

### 1.1 Architecture

- **Moteur :**
  - Built-in Render Pipeline, ancien Input Manager (`activeInputHandler: 0`).
  - TextMeshPro et uGUI, plus un HUD IMGUI (`OnGUI`).
- **Scènes générées par du code** (menus *Tools > Construire…*) :
  - `Assets/Editor/BuildCasinoScene.cs`, `BuildSlotScene.cs` et `BuildMiniJeuxScenes.cs` construisent les scènes de A à Z.
  - **Conséquence :** une modification faite à la main dans une scène (par exemple ajouter le prefab Anatidae) **sera perdue** à la prochaine régénération. Ce qui doit être présent dans chaque scène doit être ajouté **par les générateurs**.
- **État global :**
  - `GameSession` est un singleton `DontDestroyOnLoad`, créé à la demande par `GameSession.Get()` (`GameSession.cs:42-50`). Il ajoute lui-même `Sons` (`GameSession.cs:58`).
  - S'y ajoutent plusieurs champs statiques :
    - `CasinoCamera.machineDeRetour` (`CasinoCamera.cs:49`) ;
    - `SlotMachine.sessionMemo`, `toursSurMachine` et `derniereAttaque` (`SlotMachine.cs:189-191`) ;
    - `HighscoreManager.GameName` (`HighscoreManager.cs:15`).

| Script | Rôle | État |
|---|---|---|
| `Scripts/CasinoCamera.cs` | Hub (3 cubes : Meilleurs / Jouer / Pires) et salle (3 machines), déplacements de caméra | Fonctionnel |
| `Gameplay/GameSession.cs` | Jetons, chrono, série et multiplicateur, effets de la roue, chauffe, usure de la gomme, fin de partie, HUD IMGUI | Fonctionnel, fragile (voir 1.6) |
| `Gameplay/SlotMachine.cs` | Machine à sous avec arrêt manuel, décalages, quitte ou double | Fonctionnel (mode Frénésie désactivé) |
| `Gameplay/Roulette.cs` | Roue des bonus avec visée et quitte ou double | Fonctionnel |
| `Gameplay/Blackjack.cs` (1 657 lignes) | Blackjack complet : titre, commandes, mise, pari annexe, spéciales, croupier | Le plus avancé |
| `Gameplay/Gomme.cs` | Gomme saboteuse (machine à sous et roue) : alerte en 2 temps, lecture avant l'attaque du score | Fonctionnel |
| `Gameplay/GommeBlackjack.cs` | Quasi-copie de `Gomme`, muette, alerte en une rampe, événements `ARi`/`AGrimace` | Doublon |
| `Gameplay/HumeurGomme.cs` | Humeur et paliers de rage, explosion, fumée (blackjack) | **Bug d'attribut** (1.7, B1) |
| `Gameplay/Croupier.cs`, `PileJetons.cs`, `AncrageEcran.cs`, `Manette.cs`, `Couleur.cs`, `Sons.cs` | Croupier animé, piles de jetons, ancrage d'écran, lecture du joystick, couleur de cube, sons procéduraux | Fonctionnel |
| `Gameplay/BulleAdaptative.cs`, `Gameplay/Billboard.cs` | Bulle de texte, panneau tourné vers la caméra | **Inutilisés** : aucune scène, aucun `AddComponent` |
| `Scripts/MenuCarousel.cs` | Prototype de menu | Utilisé seulement par `MenuTest.unity`, hors build |
| `Scripts/InputTest.cs` | Testeur d'entrées | Scène `InputTester`, **dans le build** |
| `Anatidae/Scripts/*` | Kit de la borne : HighscoreManager, MenuManager, saisie du nom, extradata | **Non branché** sur le jeu (voir section 4) |

### 1.2 Flux de scènes

Build Settings **[CODE]** (`ProjectSettings/EditorBuildSettings.asset`) :

| Index | Scène | État |
|---|---|---|
| 0 | `Casino` | Activée |
| 1 | `Slot` | Activée |
| 2 | `Roulette` | Activée |
| 3 | `Blackjack` | Activée |
| 4 | `InputTester` | Activée |
| — | `Anatidae Welcome` | Désactivée |
| — | `Attract`, `SampleScene`, `MenuTest` | Hors build |

```
                 ┌──────────── B2 ─────────────┐
                 v                              │
[Casino : hub 3 cubes] ──B1 sur « Jouer »──> [Casino : salle 3 machines] ──B1──> Slot | Roulette | Blackjack
   ^   « Meilleurs » / « Pires » = « TODO classement »                                │
   │                                                    B2 (retour, on revient devant la même machine)
   └──────────────────────────────────────────────────────────────────────────────────┘

Fin du chrono, dans n'importe quelle scène :
  GameSession.Terminer() -> LoadScene("Casino") -> écran de fin IMGUI pendant 6 s -> la session se détruit
```

- **Le chrono démarre au premier mini-jeu, pas au hub :**
  - la session n'est créée que par `GameSession.Get()`, appelé dans les `Start()` des mini-jeux (`SlotMachine.cs:87`, `Roulette.cs:59`, `Blackjack.cs:227`) ;
  - le hub n'utilise que `GameSession.Instance` (`CasinoCamera.cs:57`).
  - Ensuite le chrono tourne aussi pendant les trajets dans le hub (`GameSession.cs:77`).
- **La fin de partie sert aussi de remise à zéro pour le joueur suivant** (`GameSession.cs:64-75`, `336`).

### 1.3 État d'avancement par partie

| Partie | Ce qui marche | Ce qui manque (normal à ce stade) |
|---|---|---|
| Hub et salle | Navigation au joystick avec zone morte, retour devant la dernière machine | Classements : les panneaux affichent « TODO classement » [CODE] (`Casino.unity`) |
| Machine à sous | Boucle complète : mise, 3 arrêts, décalages, quitte ou double à la barre de timing, attaques de la gomme avec cadence progressive | Frénésie désactivée (`SlotMachine.cs:57`, `380-399`), quelques branches mortes |
| Roue | Visée, effets sur les autres machines, quitte ou double, gomme qui transforme le Jackpot en Taxe | `jauge` inutilisée (`Roulette.cs:23`, `60`) |
| Blackjack | Écran titre, écran de commandes, mise, pari sur la gomme, provocation, cartes spéciales (dorée, gomme, miroir), avantages au joystick, croupier animé, humeur et explosion de la gomme, HUD canvas complet | Corriger le double composant gomme (B1) |
| Gomme | Usure, régénération après 25 s, générations, colère, alerte en 2 temps, attaque du score | Deux implémentations divergentes |
| Fin de partie | Écran « TEMPS ÉCOULÉ / Score » (IMGUI) | Saisie du nom jamais affichée (kit absent), pas d'envoi de score |
| Classements meilleurs / pires | — | Absents |
| Site web et back-office | — | Absents du dépôt |
| Vidéo d'attract | — | `Attract.unity` est une copie vide de `SampleScene` (XR Origin), hors build |
| Mode 2 joueurs | — | Aucune entrée `P2_*` lue hors `InputTest.cs` |

### 1.4 Code mort et prototypes

| Élément | Preuve | Recommandation |
|---|---|---|
| Branche « égalité » de la machine à sous | `SlotMachine.cs:339` : `gainBrut == mise` n'arrive jamais, le plus petit gain est 3 × la mise (citron) | Supprimer |
| Mode Frénésie | `SlotMachine.cs:57`, `380-399` (désactivé) | Supprimer ou réactiver volontairement |
| `Roulette.jauge` | `Roulette.cs:23` (« inutilisée »), `60` | Supprimer |
| `Billboard.cs`, `BulleAdaptative.cs` | Aucune référence (scènes ni code) | Supprimer |
| `MenuCarousel.cs` et `MenuTest.unity` | Prototype hors build | Garder hors build ou supprimer |
| `InputTester.unity` dans le build | `EditorBuildSettings` index 4 | Retirer du build final |
| `Attract.unity` et `SampleScene.unity` | Scènes vides identiques (17 758 octets), avec un XR Origin | Supprimer ou remplacer |
| Utilitaires Anatidae non utilisés | `ExtradataManager.cs`, `TestExtradataStorage.cs` | À brancher pour le back-office (section 4) |
| `Assets/gomme/` et `Assets/gomme.zip` | Non suivis par Git : environ 11 Mo de MP4 plus 2 `.html` | Sortir de `Assets/` ou ignorer, sinon Unity les importe |

### 1.5 Doublons

1. **`Gomme.cs` et `GommeBlackjack.cs`** : environ 200 lignes quasi identiques, avec la même formule d'alerte (`Gomme.cs:78-79`, `GommeBlackjack.cs:86-87`). Les deux ont divergé :
   - la version de la machine à sous a l'alerte en 2 temps, `lectureAvant` et `alerteMin` (`Gomme.cs:62-82`) ;
   - la version du blackjack est muette et a des événements.

   Chaque correction devra être faite deux fois, et le bug B1 vient directement de ce doublon.
   *Piste :* une seule classe `Gomme` avec des options (`muette`, `alerteEnDeuxTemps`, événements), ou une interface `IGomme` que `GameSession` interroge.
2. **Lecture du joystick à 4 endroits** :
   - `Manette.cs`, utilisé par le blackjack ;
   - `SlotMachine.DirectionJoystick` (`SlotMachine.cs:638-646`) ;
   - `CasinoCamera.LireEntrees` (`CasinoCamera.cs:84-94`) ;
   - `MenuCarousel`.

   *Piste :* tout passer par `Manette`.
3. **Visuels construits à la volée** avec `CreatePrimitive` et `renderer.material.color`, répétés dans :
   - `Blackjack.cs:1152`, `1163`, `1421` ;
   - `PileJetons.cs:136`, `143` ;
   - `Roulette.cs:281`, `329` ;
   - `HumeurGomme.cs:243`.

   Ce n'est pas du code mort, mais c'est la source principale des problèmes de performance (section 2).
4. **Deux HUD** : l'IMGUI de `GameSession.cs:357-409` et le canvas du blackjack, qui masque le premier par `masquerHUD`.

### 1.6 Scripts partagés fragiles

- **`GameSession`**
  - Cycle de vie : après `Terminer()`, `Get()` renvoie une session **terminée** pendant 6 s (`GameSession.cs:42-50` et `64-75`). C'est la source du bug B2.
  - Cible de l'attaque du score : `TenterAttaqueScore` cherche d'abord un `Gomme`, puis un `GommeBlackjack` (`GameSession.cs:163-174`). Le résultat dépend donc des composants présents dans la scène (bug B1).
- **`HumeurGomme`** : l'attribut `[RequireComponent(typeof(Gomme))]` (`HumeurGomme.cs:12`) ne correspond pas au composant réellement utilisé, `GommeBlackjack` (`HumeurGomme.cs:67`, `91`).
- **Compteurs statiques de la machine à sous** (`SlotMachine.cs:189-191`) : remis à zéro via `sessionMemo`. Ça marche, mais c'est un état caché qui survit aux scènes.
- **Le bouton B3 a plusieurs sens** : pichenette (`Gomme.cs:121`, `GommeBlackjack.cs:101`) et provocation (`Blackjack.cs:563`). Tant qu'il n'y a qu'une seule gomme, ça va ; avec deux (B1), les deux lectures se chevauchent.

### 1.7 Bugs et risques de plantage

| # | Gravité | Problème | Preuve | Conséquence |
|---|---|---|---|---|
| **B1** | **Haute** | **Deux gommes sur le même objet au blackjack.** Le générateur ajoute `GommeBlackjack`, puis `HumeurGomme`, dont le `RequireComponent(typeof(Gomme))` ajoute **aussi** un `Gomme`. | [CODE] `HumeurGomme.cs:12` contre `67`/`91` ; `Blackjack.unity` : l'objet fileID 2041243429 porte `Gomme`, `GommeBlackjack` et `HumeurGomme` | 1) Deux `Update()` écrivent l'échelle à chaque image, et la couleur pendant les alertes (`Gomme.cs:200-232`, `GommeBlackjack.cs:183-224`), puis `HumeurGomme.LateUpdate` écrase position et couleur. 2) **L'attaque du score au blackjack est lancée par le `Gomme` caché** (`GameSession.cs:163` le trouve en premier) : elle n'est pas muette, son tremblement et sa couleur sont écrasés par `HumeurGomme`, le chrono de décision n'est pas figé (`Blackjack.cs:222`, `546` ne regardent que `GommeBlackjack`) et le HUD n'affiche pas « B3 : PICHENETTE ! » (`Blackjack.cs:959`). Le plus gros moment de rage du jeu est presque invisible dans ce mini-jeu. 3) Un B3 pendant cette attaque peut aussi déclencher `Provoquer()` (`Blackjack.cs:563`). |
| **B2** | **Haute (blocage)** | **Blocage en fin de partie.** Pendant les 6 s de l'écran de fin, le hub laisse entrer dans une machine (`CasinoCamera.cs:157-161`, aucun test de `EnCours`). Le mini-jeu récupère alors la session terminée, puis son `Update()` sort avant de lire B2 (`SlotMachine.cs:111`, `Roulette.cs:68`, `Blackjack.cs:258`). | [CODE], non reproduit en jeu | Le joueur est bloqué. Au bout de 6 s, `Gomme.Update` (`Gomme.cs:204-207`) appelle `Get()` et crée une **session fantôme** de 180 s. Le mini-jeu garde l'ancienne référence et reste bloqué jusqu'à la fin de cette session fantôme, soit **environ 3 min 06 s**. Sans le `MenuManager` (absent), aucun retour automatique n'existe. |
| **B3** | Moyenne (borne uniquement) | **`CapsuleCollider` retiré du build.** `CreatePrimitive(Cylinder)` (`PileJetons.cs:136`, `143`) ajoute un `CapsuleCollider`, mais la classe a été supprimée par le *Strip Engine Code* car aucune scène n'en contient. | [MESURÉ] Console du build : `Can't add component because class 'CapsuleCollider' doesn't exist!`, au moins 8 fois par passage au blackjack, à chaque échelle de limitation | Invisible dans l'éditeur. Les jetons s'affichent quand même (capture d'écran), mais chaque jeton écrit une erreur dans la console, ce qui coûte cher en WebGL. *Correctifs :* `link.xml` qui préserve `UnityEngine.CapsuleCollider`, ou un mesh de cylindre partagé au lieu de `CreatePrimitive`. |
| **B4** | Moyenne | **L'effacement d'un chiffre peut ramener le score à 0.** `Remove(...).TrimStart('0')` : 1 000 → « 000 » → 0, 10 500 → « 0500 » → 500. | [CODE] `GameSession.cs:177-186` | Une partie entière effacée d'un coup, sans que le joueur puisse le prévoir. Frustration jugée injuste (section 3). Avec les scores de la machine à sous (dizaines de milliers, section 3.2), le premier chiffre retiré fait perdre environ 90 % du score. |
| **B5** | Moyenne | **Chance d'attaque par carte sans plafond au blackjack.** | [CODE] `Blackjack.cs:703` (`chanceGommeBase + 0.3·mise + 0.07·chauffe + BonusChanceGomme + palier`), pas de `Min` | Peut dépasser 1 (Gomme enragée +0,5, colère 6 × 0,06, chauffe 10 × 0,07). Avec le pari annexe payé même si l'attaque est contrée (`Blackjack.cs:121`, `280`), c'est un ×3 garanti (section 3). |
| **B6** | Moyenne | **Fin du chrono pendant une main** : chargement immédiat du hub (`GameSession.cs:337-338`). | [CODE] | La mise est perdue (elle est retirée dès `DebuterTour`, `GameSession.cs:108-110`), tout comme le gain en jeu du quitte ou double et le pari annexe. Frustration subie, pas méritée. |
| **B7** | Faible | **La saisie du nom n'a pas de chemin d'exécution.** `ShowHighscoreInput` n'est appelé que si `HighscoreManager.Instance` existe (jamais), sans `FetchHighscores` ni `IsHighscore`. | [CODE] `GameSession.cs:341-342`, `HighscoreManager.cs:150-152` | Aucun score enregistré. Les scores **négatifs** (dette, classement des pires) ne sont pas validés côté serveur **[NON VÉRIFIABLE]**. |
| **B8** | Faible | `Shader.Find("Sprites/Default")` en WebGL | [CODE] `Blackjack.cs:237` | Ici sans effet, le shader fait partie des *Always Included* par défaut et aucune erreur n'a été vue [MESURÉ]. Mais c'est fragile si quelqu'un modifie la liste. Préférer un matériau référencé. |
| **B9** | Faible | Matériaux instanciés par `renderer.material` et jamais détruits | [CODE] `Couleur.cs:11`, `Blackjack.cs:1191-1217`, `PileJetons.cs:141`, `148`, `HumeurGomme.cs:250` | Fuite limitée à une visite de scène, puisque `LoadScene` décharge les assets inutilisés. Mais elle casse le batching (section 2). |
| **B10** | Faible | Le pari annexe et la fin de partie dépendent de `FindAnyObjectByType` au moment de l'attaque | [CODE] `GameSession.cs:163`, `171` | Correct avec une seule gomme par scène. Cassé par B1. |

---

## 2. Performance

### 2.1 Analyse statique classée par impact

| Impact | Cause | Preuve | Effet |
|---|---|---|---|
| **Fort** | **Éclairage du blackjack** : une directionnelle, un spot à ombres douces et deux lumières ponctuelles (gomme, croupier) en *forward* : chaque objet éclairé par une lumière supplémentaire est redessiné | [CODE] `BuildMiniJeuxScenes.cs`, `Blackjack.unity` (4 lumières) ; `QualitySettings` niveau WebGL par défaut « High » : `pixelLightCount 2`, ombres douces, 2 cascades, distance 40 | 500 draw calls et 275 SetPass au repos [MESURÉ] |
| **Fort** | **Batching désactivé et matériaux instanciés** : `renderer.material.color` crée un matériau par objet, et le batching statique et dynamique est coupé pour WebGL | [CODE] `ProjectSettings.asset` (batching WebGL 0/0) ; `Couleur.cs:11` sur les cubes de décor des trois mini-jeux | Chaque cube coûte au moins un draw call |
| **Fort** | **Cartes construites en primitives** : 2 cubes et un TMP par carte, recréés à chaque main (paquet neuf par main, `Blackjack.cs:509`) | [CODE] `Blackjack.cs:1150-1217` | Jusqu'à 753 draw calls en jeu [MESURÉ] |
| Moyen | Objets créés et détruits en continu : fumée jusqu'à 14 cubes par seconde (`HumeurGomme.cs:236-270`), miettes (`Blackjack.cs:1415-1430`), piles de jetons reconstruites (`PileJetons.cs:106`), cases de la roue recréées à chaque changement d'état (`Roulette.cs:261`) | [CODE] | Allocations et pics d'images : jusqu'à 327 ms en jeu au blackjack à 6x [MESURÉ] |
| Moyen | Textes TMP réécrits à chaque image, avec *autosize* : 15 textes de la machine à sous (`SlotMachine.cs:582`, `592-612`, appelé à chaque image `L250`), chaînes du blackjack (`Blackjack.cs:255-287`, `974-999`) | [CODE] | Régénération des meshes de texte et déchets mémoire. Faible impact mesuré sur la machine à sous (≥ 53 FPS à 6x). |
| Moyen | HUD IMGUI : `OnGUI` est appelé plusieurs fois par image, avec des chaînes interpolées à chaque appel | [CODE] `GameSession.cs:357-409` | Allocations par image. Non mesurable en release (voir 2.2). |
| Faible | `SceneManager.GetActiveScene().name` à chaque image | [CODE] `Sons.cs:128` | Une chaîne allouée par image |
| Faible | `GameSession.Get()` et `AppliquerTaille` à chaque image | [CODE] `Gomme.cs:200-207` | Négligeable |
| Faible | Ombres douces des directionnelles dans toutes les scènes | [CODE] scènes | Coût GPU, non émulé par la limitation CPU |

### 2.2 Mesures dans le navigateur

**Protocole :**
- Build WebGL de la copie temporaire, servi en local sans compression.
- Chrome piloté par Playwright, fenêtre 1920×1080, `deviceScaleFactor 1`.
- `Emulation.setCPUThrottlingRate` réglé à 1, 4 puis 6 par le protocole CDP.
- Pour chaque scène : 10 s **au repos**, puis 25 à 50 s **en jeu** avec des appuis automatiques (B1/B2/B3/joystick au clavier).
- Les mesures viennent d'un script ajouté **à la copie seulement** (`AuditBoot.cs`), qui lit les compteurs `ProfilerRecorder` toutes les 2 s.

**[MESURÉ]** FPS (médiane, avec le minimum entre parenthèses), draw calls et SetPass en médiane :

| Scène | 1x repos | 1x jeu | 4x repos | 4x jeu | 6x repos | 6x jeu | Draw calls (max) | SetPass | Triangles | Renderers max |
|---|---|---|---|---|---|---|---|---|---|---|
| Casino (hub) | 60 | 60 (57,5) | 60 | 60 (59,5) | **43,9** (34,5) | **49,1** (37,5) | 62 (62) | 24 | 2,4 k | 23 |
| Machine à sous | 60 | 60 (59,9) | 60 | 60 (59,9) | 53,7 (47,2) | 58,0 (42,0) | 53 (65) | 22 | 0,6-0,8 k | 31 |
| Roue | 60 | 60 (60) | 60 | 60 (57,5) | 57,2 (43,8) | 50,4 (43,5) | 98 (99) | 50 | 1,3-1,5 k | 30 |
| **Blackjack** | 60 | 60 (59,9) | **19,5** (18,1) | **19,9** (13,9) | **22,8** (15,4) | **18,3** (12,8) | **500 (753)** | **275-297** | **26,6 k** | **131** |

Autres valeurs [MESURÉ] :
- **Pires images (max ms) :**
  - blackjack : 220 ms à 4x en jeu, 327 ms à 6x en jeu ;
  - roue : 149 ms à 6x ;
  - hub : 101 ms à 1x, pic isolé au premier passage dans la salle (cause probable : premier affichage, compilation de shaders **[ESTIMÉ]**).
- **P95 du temps d'image au blackjack :** 65-69 ms à 4x, 57-72 ms à 6x.
- **Tas managé :** au plus 2,5 Mo dans toutes les scènes.
- **GPU vu par le navigateur :** `ANGLE (NVIDIA GeForce RTX 4060 Laptop GPU, Direct3D11)`.

**Lecture des résultats :**
- **60 FPS est le plafond du navigateur**, synchronisé sur l'écran. À 1x, toutes les scènes l'atteignent.
- **Le blackjack s'effondre dès 4x : environ 20 FPS.** C'est la seule scène qui dépasse 100 draw calls ; elle en a 5 à 10 fois plus que les autres. En WebGL, chaque draw call passe par JavaScript (CPU), d'où la sensibilité à la limitation.
  - Les valeurs à 4x et à 6x sont proches (environ 18-23 FPS). Explication probable **[ESTIMÉ]** : une partie du coût est exécutée dans le processus GPU de Chrome, que la limitation CPU ne ralentit pas.
- **Le hub perd 25 % à 6x** malgré ses 62 draw calls. Cause probable **[ESTIMÉ]** : deux lumières temps réel avec ombres douces.

**Limites de la mesure (à lire avant d'extrapoler) :**
- La limitation CPU n'agit que sur le thread principal de la page. **Le GPU n'est pas limité** : les coûts GPU (ombres douces, lumières par pixel, remplissage en 1080p) d'une borne modeste ne sont **pas représentés**. Pour le blackjack, le risque réel est donc **plutôt sous-estimé**.
- Chrome a tourné en mode *headless* (avec accélération GPU matérielle). Le rendu final dans une fenêtre visible peut légèrement différer.
- L'allocation mémoire par image (`GC Allocated In Frame`) **n'est pas disponible en build release** (valeur « na »). Les déchets mémoire signalés en 2.1 viennent de la lecture du code, pas d'une mesure.
- Le script d'audit compte les renderers toutes les 2 s (`FindObjectsByType`), ce qui ajoute un léger coût.
- Les appuis automatiques ne jouent pas « bien » : sur la machine à sous, le bot est tombé à 0 jeton en environ 35 s (capture d'écran, voir l'annexe).

### 2.3 Taille du build

Build release, compression **désactivée** comme dans le projet (`webGLCompressionFormat: 2`), stripping managé « Low », exceptions « Explicitly thrown only ».

| Fichier | Non compressé [MESURÉ] | gzip -9 [MESURÉ¹] | Brotli q11 [MESURÉ¹] |
|---|---|---|---|
| `WebGLBuild.wasm` | 31,25 Mo | 8,61 Mo | 5,87 Mo |
| `WebGLBuild.data` | 6,62 Mo | 2,43 Mo | 1,88 Mo |
| `WebGLBuild.framework.js` | 0,43 Mo | 0,09 Mo | 0,08 Mo |
| `WebGLBuild.loader.js` | 0,03 Mo | 0,01 Mo | 0,01 Mo |
| **Total** | **38,33 Mo** | **11,14 Mo** | **7,83 Mo** |

¹ Les fichiers du build ont été recompressés avec Node `zlib`, et non avec la compression intégrée d'Unity. L'ordre de grandeur est fiable à quelques pourcents près. 1 Mo = 10⁶ octets.

**Contenu de `.data`** [MESURÉ, rapport de build] :

| Élément | Taille |
|---|---|
| Logo du splash Unity | **2,80 Mo** (42 % du fichier) |
| `LiberationSans SDF` | 1,08 Mo |
| `unity_builtin_extra` | 0,65 Mo |
| `LiberationSans.ttf` (police dynamique) | 0,35 Mo |
| `EmojiOne.png` | 0,35 Mo |

**Comparaison avec le build de référence du kit** [MESURÉ] (`Tester.tar`, suivi dans le dépôt) : son `.wasm` pèse 13,95 Mo, celui de Rage Casino est **2,2 fois plus gros**. Causes probables **[ESTIMÉ]** :
- des paquets inutiles au jeu sont embarqués : `com.coplaydev.unity-mcp`, AI Navigation, Timeline, Multiplayer Center (leurs `MonoScript` apparaissent dans le rapport de build) ;
- beaucoup de modules moteur sont activés (XR, VR, Terrain, Cloth, Vehicles, Video…) ;
- le stripping est réglé sur « Low ».

### 2.4 Temps de chargement

**[MESURÉ]** sur cette machine, build servi en local sans compression, cache vide à chaque essai :

| Limitation | Moteur prêt et 1re scène chargée | Scène demandée affichée (précision ±2 s) |
|---|---|---|
| 1x | 1,4-2,3 s | 4,0-4,8 s |
| 4x | 3,4-3,9 s | 6,2-7,2 s |
| 6x | 5,0-7,5 s | 8,4-10,0 s |

**[ESTIMÉ]** Sur la borne, servie en local, le téléchargement est négligeable : le temps se joue sur la compilation du wasm et le démarrage. Si son processeur est 4 à 6 fois plus lent que celui-ci, compter **environ 4 à 10 s** avant le hub. Le splash Unity s'ajoute à ce temps.

### 2.5 Réglages WebGL recommandés

| Réglage | Actuel [CODE] | Recommandé | Pourquoi |
|---|---|---|---|
| Compression | Disabled | **Gzip + Decompression Fallback**, ou Brotli si le serveur de la borne envoie `Content-Encoding` | Passe de 38 à 8-11 Mo. Le *fallback* fonctionne quels que soient les en-têtes du serveur, qui sont inconnus [NON VÉRIFIABLE]. |
| Splash Unity | Activé (`m_ShowUnitySplashScreen: 1`) | **Désactivé** (autorisé en Unity 6, même en Personal) | −2,8 Mo de `.data` et quelques secondes au démarrage |
| Managed stripping | Low | **Medium**, puis tester ; `link.xml` pour `CapsuleCollider` (bug B3) | Taille du wasm |
| Strip Engine Code | Activé | Garder, mais avec `link.xml` | Bug B3 |
| Paquets | `unity-mcp`, `ai.navigation`, `multiplayer.center`, `timeline`, modules XR/VR/Terrain/Cloth/Vehicles/Wind/Video… | **Retirer ce qui n'est pas utilisé**. Garder `unity-mcp` seulement s'il est réservé à l'éditeur (son *Runtime* est dans le build) | Taille du wasm |
| Optimisation du code | Par défaut | « Runtime Speed with LTO » pour le build final | Performance CPU |
| Exceptions | Explicitly thrown only | Garder | Bon compromis |
| Qualité WebGL | « High » : 2 lumières par pixel, ombres douces, 2 cascades | **Niveau « Borne » dédié** : 1 lumière par pixel, ombres dures ou aucune, 1 cascade, distance 15-20 | Voir 2.1 |
| Batching | Statique 0, dynamique 0 | **Batching statique activé** (décor marqué *static*), GPU instancing sur les matériaux | Draw calls |
| Data caching | Activé | Garder | Rechargements plus rapides |
| Nom du produit | `AnatidaeBase` / `ThreeLittleMages` ; titre « Unity Web Player \| AnatidaeBase » | Nom du jeu | Conformité (section 4) |

### 2.6 Optimisations priorisées

1. **Éclairage du blackjack** : une seule lumière temps réel. Ombres dures, ou une ombre factice sous les cartes et la gomme. Remplacer les lumières ponctuelles par de l'émissif ou des halos. *Gain attendu le plus fort.*
2. **Matériaux** : `sharedMaterial` plus `MaterialPropertyBlock` (ou une petite palette de matériaux partagés) au lieu de `renderer.material`. Activer le GPU instancing et le batching statique du décor. Objectif **[ESTIMÉ]** : moins de 150 draw calls au blackjack.
3. **Cartes, jetons, fumée, miettes** : réserve d'objets réutilisés (*pooling*), créée une fois au chargement. Une carte = un seul mesh (fond et cadre fusionnés) et un TMP.
4. **Textes** : ne réécrire un TMP que si sa valeur change (comparer avec la valeur précédente). Désactiver l'*autosize* sur les textes mis à jour souvent.
5. **HUD** : remplacer l'IMGUI de `GameSession` par un canvas TMP, comme celui du blackjack.
6. **Build** : compression, splash, paquets, `link.xml`, stripping (voir 2.5).
7. **Hub** : ombres de la directionnelle dures ou précalculées.

### 2.7 Refaire la mesure soi-même (sur la borne ou avec le Profiler)

**A. Chrome DevTools (sans rien modifier) :**
1. Faire un build WebGL et le servir, par exemple avec `npx http-server <dossier> -p 8080`, ou sur le serveur de la borne.
2. Ouvrir Chrome, puis DevTools (F12), onglet **Performance**, roue dentée : **CPU : 4x slowdown**, puis 6x.
3. `Ctrl+Shift+P`, puis « Show frame rendering stats » : un compteur de FPS s'affiche.
4. Pour chaque scène, enregistrer 20 s (bouton ⏺) au repos puis en jouant. Lire les FPS, la durée des images et les longues tâches sur le thread principal.

**B. Unity Profiler :**
1. *Build Settings* : cocher **Development Build** et **Autoconnect Profiler**, puis *Build And Run*.
2. Window > Analysis > **Profiler** : la page WebGL se connecte toute seule.
3. Regarder les modules CPU (`Camera.Render`, `Shadows.RenderShadowmap`, scripts), Rendering (Batches, SetPass) et Memory (GC Alloc par image, **disponible seulement en Development Build**).
4. Le **Frame Debugger** (Window > Analysis) montre chaque draw call. Utile pour vérifier l'effet des lumières supplémentaires au blackjack.

**C. Scripts de cet audit (réutilisables)** : voir l'annexe. `measure.js` refait exactement le tableau 2.2.

---

## 3. Gameplay

### 3.1 Par mini-jeu

#### Machine à sous

| | |
|---|---|
| **Points positifs** | Arrêt **manuel** des rouleaux (`SlotMachine.cs:239-249`) : l'échec vient du joueur, c'est le bon ressort d'un jeu de rage. Décalages payants. Quitte ou double en barre de timing (`SlotMachine.cs:477-500`). Chauffe qui accélère les rouleaux (`L172`). La gomme efface le 7 d'un rouleau encore en rotation (`L214-231`). Cadence d'attaque progressive avec tours de grâce (`L178-205`). Alerte jamais sous 0,6 s (`L53`). |
| **Points négatifs** | **Stratégie dominante** (voir 3.2) : viser le 7 à la mise 25 rapporte des **dizaines de milliers de jetons** [SIMULÉ]. Le multiplicateur ×5 s'applique au gain brut (`L329`). Le décalage coûte 1 jeton quelle que soit la mise (`L59`, `296`). À l'inverse, un débutant qui arrête au hasard récupère 25,6 % de ses mises [CODE, calcul exact] et finit à 0. |
| **Points flous** | B1 a trois sens selon la phase (lancer, arrêter, doubler). Les commandes du décalage (gauche/droite pour le rouleau, haut/bas pour décaler, B1 pour valider) sont écrites à 60 % de la taille (`L312-313`). Le message « Pas assez de jetons » ne dit pas d'aller au blackjack, seul jeu où la dette est permise. |
| **Mauvaise frustration** | À 0 jeton, la machine à sous est **inutilisable** et le chrono continue (observé pendant la mesure, capture `shot_Slot_x1.png`). La fin du chrono pendant un quitte ou double fait perdre le gain en jeu (B6). |

#### Roue des bonus

| | |
|---|---|
| **Points positifs** | Très lisible : une roue, un bouton, des cases de tailles différentes (`Roulette.cs:39-41`). C'est le **liant entre les jeux** : ses effets s'appliquent aux tours joués ailleurs (`GameSession.cs:108-120`). Quitte ou double avec une case qui rétrécit et une roue qui accélère (`L35`, `L98`). La gomme transforme le Jackpot en Taxe (`L130-143`). |
| **Points négatifs** | Pour un joueur précis, le Jackpot (20°, soit 167 ms à 120°/s) est presque garanti, et les doublements montent à 24 ou 48 tours (tableau 3.2.3). Les effets durent en **tours**, pas en secondes : 24 tours de « Série protégée » équivalent à un ×5 permanent [SIMULÉ : 1 928 jetons contre 575 au blackjack]. Le prix fixe de 10 jetons devient négligeable dès 200 jetons. |
| **Points flous** | « Tours » veut dire tours joués **sur les autres machines** : ce n'est pas expliqué. L'effet n'est rappelé que dans le HUD IMGUI, en 28 px en haut à gauche (`GameSession.cs:385-391`). « La gomme dort sur la roue » (`L111`) : on ne comprend pas qu'il faut attendre la fin de l'effet. |
| **Mauvaise frustration** | Arrêt au hasard : 62,5 % de malus [CODE, 225° sur 360°]. Un joueur qui n'a pas compris la visée paie 10 jetons pour se pénaliser. |

#### Blackjack

| | |
|---|---|
| **Points positifs** | Le mini-jeu le plus abouti : écrans titre et commandes, pari **sur** la gomme (`Blackjack.cs:121`), provocation (`L1061`), cartes spéciales (`L1126-1128`), avantages au joystick (voir la carte suivante, doubler), chrono de décision qui raccourcit avec la chauffe (`L139-140`, `534`), humeur de la gomme par paliers jusqu'à l'explosion, croupier qui réagit. **Bon game feel** : jetons qui volent, confettis, miettes, flashs, secousses. Barre de commandes toujours visible en bas d'écran. |
| **Points négatifs** | **Espérance positive pour tout le monde** [SIMULÉ] : même un débutant qui tire jusqu'à 17 finit en moyenne au-dessus des 100 jetons de départ. Le multiplicateur s'applique au retour brut, **mise comprise** (`L866`) : à ×5, une victoire rend 10 fois la mise. Une égalité ne casse pas la série (`L888`). Le pari annexe paie ×3 même si l'attaque est contrée (`L121`, `280`). Combiné à la provocation et à la chance sans plafond (B5), il est gagné **88 % du temps** [SIMULÉ]. « Voir la suivante » coûte 3 jetons quelle que soit la mise (`L144`). |
| **Points flous** | Beaucoup de systèmes pour une borne : mise, pari, spéciales, provocation, avantages, chauffe, humeur. Une carte « effacée » compte toujours mais n'est plus lisible : beaucoup de joueurs croiront qu'elle a disparu. |
| **Mauvaise frustration** | Chrono de décision dépassé = on reste (`L551-558`). C'est voulu, mais à 1,5 s (chauffe maximale) c'est très court pour un débutant. L'attaque du score est quasi invisible (B1). |

#### La gomme, fil rouge

- **Points positifs :**
  - un antagoniste **incarné et contrable** (pichenette sur B3) ;
  - alerte en 2 temps (appuyer trop tôt fait échouer, `Gomme.cs:23`, `105`, `121-123`) : on ne peut pas marteler le bouton ;
  - usure, régénération, générations plus rapides, colère.
- **Points négatifs :**
  - avec une gomme usée, de 2e génération ou plus, et à colère 6, l'alerte descend au plancher de **0,3 s** (`Gomme.cs:78-81`, ×0,85^génération ×0,88^colère), sauf à la machine à sous (plancher 0,6 s) ;
  - avec la fenêtre « trop tôt » de 35 %, il reste moins de 0,2 s utile, sous le temps de réaction de beaucoup de joueurs **[ESTIMÉ]** ;
  - cela touche la roue et le blackjack, qui n'ont pas de plancher.

### 3.2 Équilibrage : simulations Monte-Carlo

> **[SIMULÉ]** Script `sim.py` (voir l'annexe). Pour chaque ligne, 4 000 parties de 180 s, graine fixe.
>
> **Ce qui reproduit le code :**
> - règles, paiements et multiplicateur ;
> - effets, chauffe, usure, générations et colère de la gomme ;
> - chances d'attaque, cartes spéciales, croupier qui reste sur 17 ;
> - attaque du score avec `TrimStart`, perte de la main en cours à la fin du chrono.
>
> **Hypothèses (non mesurées) :**
> - précision d'arrêt du joueur (écart-type σ) : expert 40 ms, moyen 70 ms, « moyen lent » 120 ms, débutant au hasard ;
> - temps de réaction, oublis et appuis trop tôts sur la pichenette ;
> - temps de décision ;
> - une seule machine pendant toute la partie, sans trajets ;
> - blackjack sans split ni « peek » du croupier ;
> - au blackjack, l'attaque du score (B1) est contrée trois fois moins souvent, puisqu'elle est presque invisible.
>
> Les valeurs absolues dépendent fortement de σ. **Ce sont les écarts entre stratégies et entre jeux qui comptent.**

#### 3.2.1 Blackjack : score final (départ 100 jetons)

| Stratégie | Moyenne | Médiane | P10 | P90 | % fini en dette | Mains / partie | Contres réussis |
|---|---|---|---|---|---|---|---|
| Expert, stratégie de base, mise 10 (par défaut) | 198 | 165 | 28 | 410 | 2,9 % | 19,1 | 93 % |
| Expert, mise 50 (max) | 575 | 340 | −125 | 1 625 | 20,6 % | 18,8 | 93 % |
| **Expert, mise 50 + pari 25 + provocation** | **922** | 765 | 114 | 1 935 | 3,0 % | 16,5 | pari gagné **88 %** |
| Expert, mise 50 + « voir la suivante » de 12 à 16 | 895 | 623 | −18 | 2 223 | 11,3 % | 16,9 | 93 % |
| Joueur moyen, mise 50 | 531 | 300 | −150 | 1 480 | 21,7 % | 18,3 | 72 % |
| Débutant (tire jusqu'à 17), mise 10 | 155 | 135 | 28 | 300 | 2,6 % | 17,0 | 28 % |
| Débutant, mise 50 | 303 | 150 | −200 | 1 045 | 31,4 % | 16,6 | 28 % |
| Expert, mise 50, **Série protégée 24 tours** (roue) | **1 928** | 1 775 | 150 | 3 950 | 4,2 % | 18,8 | 93 % |

Taux de victoire des mains : 41 à 44 %, comme un vrai blackjack. **C'est le multiplicateur appliqué à la mise qui rend le jeu rentable**, pas la chance.

#### 3.2.2 Machine à sous : score final

| Profil | Mise | Moyenne | Médiane | P10 | P90 | Triples | Tours / partie |
|---|---|---|---|---|---|---|---|
| Débutant, arrêts au hasard, encaisse | 5 | **1** | 0 | 0 | 0 | 5,7 % | 27 |
| Moyen (σ 70 ms), vise le 7, 1 double | 5 | 9 472 | 9 704 | 6 240 | 12 501 | 94 % | 17 |
| Moyen, vise le 7, 1 double | 25 | **46 864** | 48 431 | 30 272 | 62 159 | 94 % | 17 |
| « Moyen lent » (σ 120 ms), vise le 7, 1 double | 25 | 22 093 | 21 357 | 9 973 | 35 754 | 80 % | 17,5 |
| Expert (σ 40 ms), doubles « optimaux » | 25 | 59 545 | 51 799 | 23 798 | 103 799 | 99,9 % | 12 |
| Expert, sans décalage ni double | 25 | 11 620 | 10 975 | 5 950 | 17 975 | 45 % | 26 |

Taux de retour exact avec des arrêts au hasard (×1, sans décalage) **[CODE, calcul]** : **25,6 %**.

**Constat :** la machine à sous est **100 fois plus rentable que le blackjack** pour un joueur qui vise. Ce résultat tient même avec une précision médiocre (σ 120 ms). En même temps, elle est ruineuse pour un débutant. Le classement des meilleurs serait monopolisé par la machine à sous, et la promesse d'un « casino truqué » est inversée : c'est la maison qui se fait plumer.

#### 3.2.3 Roue : probabilités de réussite [CODE, calcul analytique, σ = hypothèse]

| Cible | Fenêtre | σ 40 ms | σ 70 ms | σ 120 ms |
|---|---|---|---|---|
| Jackpot (20° à 120°/s) | 167 ms | 96 % | 77 % | 51 % |
| Bonus de 40° | 333 ms | ≈100 % | 98 % | 84 % |
| Double 1 (90° à 156°/s) | 577 ms | ≈100 % | ≈100 % | 98 % |
| Double 2 (60° à 203°/s) | 296 ms | ≈100 % | 97 % | 78 % |
| Double 3 (40° à 264°/s) | 152 ms | 94 % | 72 % | 47 % |
| Double 4 (28° à 343°/s) | 82 ms | 69 % | 44 % | 27 % |

Arrêt au hasard : 37,5 % de bonus, 5,6 % de Jackpot. Une attaque de la gomme a lieu dans au moins 50 % des lancers (`Roulette.cs:36`, `126`).

#### 3.2.4 Pistes de rééquilibrage testées [SIMULÉ]

| Variante (mêmes joueurs) | Moyenne avant | Moyenne après |
|---|---|---|
| BJ expert mise 50 : **multiplicateur appliqué au gain net seulement** | 575 | **326** |
| BJ expert 50 + pari + provocation : **pari payé seulement si la gomme efface** | 922 | **424** (pari gagné 14 % au lieu de 88 %) |
| BJ débutant mise 10 : multiplicateur sur le gain net | 155 | 126 |
| Machine à sous, moyen, mise 25 : décalage au prix d'une mise | 46 864 | 46 479 (aucun effet) |
| … et rouleaux qui « glissent » d'une case 40 % du temps | 46 864 | 31 391 |
| … et multiplicateur sur le gain net | 46 864 | 29 997 |

**Conclusions :**
- **Blackjack :** deux changements de quelques lignes ramènent les scores dans une plage où la dette redevient fréquente (27-31 %), ce qui colle au thème. Le premier applique le multiplicateur au gain net (`Blackjack.cs:866`, `SlotMachine.cs:329`). Le second paie le pari si la gomme **efface**, et plafonne la chance à 0,9 (`Blackjack.cs:280`, `703`).
- **Machine à sous :** le problème est **structurel**. Un 7 visible et visable, payé 20 fois puis multiplié par 5, ne se corrige pas avec des retouches. Pistes, à combiner :
  1. un **glissement décidé par la machine**, comme les « suberi » des pachislots japonais, où le rouleau peut glisser de quelques cases pour refuser une ligne gagnante : le joueur garde l'adresse, la maison garde la main ;
  2. un 7 payé environ 8 au lieu de 20 ;
  3. un multiplicateur plafonné à ×2 sur cette machine ;
  4. une vitesse de départ plus élevée.

  Objectif proposé **[ESTIMÉ]** : des scores du **même ordre de grandeur** dans les trois jeux (quelques centaines à quelques milliers), pour que le choix de machine reste une décision.

### 3.3 Boucle globale

- **Points positifs :**
  - partie courte et chronométrée (180 s) ;
  - la dette crée un vrai classement des « pires » ;
  - la roue relie les jeux entre eux ;
  - la chauffe par machine pousse à changer de jeu (`GameSession.cs:260-279`).
- **Points négatifs :**
  - une stratégie dominante (machine à sous à la mise 25) rend les autres jeux inutiles pour le classement des meilleurs ;
  - les ordres de grandeur sont incomparables : 10⁴ à 10⁵ à la machine à sous, 10² à 10³ au blackjack ;
  - pour le classement des pires, perdre volontairement est facile : mise 50 au blackjack et tirer jusqu'à sauter. C'est peut-être voulu, mais à concevoir comme un vrai mode (voir 3.5).
- **Difficulté croissante** [CODE] :
  - **Existe, mais seulement localement :**
    - la machine à sous a une rampe sur 90 s (`SlotMachine.cs:195`) ;
    - la chauffe monte d'un cran par tour et redescend de 0,05 par seconde (`GameSession.cs:261-263`) ;
    - les générations et la colère de la gomme raccourcissent l'alerte ;
    - le blackjack a des paliers d'humeur.
  - **Manque :** une rampe **globale** liée au temps de partie. Au blackjack et à la roue, la 170e seconde ressemble à la 10e, à la chauffe près. *Piste :* une propriété `GameSession.Progression` (0 → 1 sur `dureePartie`), lue par les trois jeux (chance d'attaque, vitesse, plafonds), plus un **final des 20 dernières secondes** (gomme enragée, musique accélérée, attaque du score garantie et contrable).

### 3.4 Comparaison avec des jeux existants

| Jeu | Ce qu'il fait bien | Ce que Rage Casino peut en tirer |
|---|---|---|
| **Balatro** | Règles du poker détournées par des jokers qui cassent les règles ; scores exponentiels **encadrés** par des paliers (« antes ») qui montent | Les effets de la roue sont des jokers temporaires : les afficher en grand comme tels. Ajouter un **objectif qui monte** (« atteins 300 avant 1:00 ») pour structurer les 3 minutes et éviter l'explosion incontrôlée des scores. |
| **Luck be a Landlord** | Machine à sous dont on construit les rouleaux | Laisser le joueur « acheter » un symbole ou un décalage à la roue, avec un coût proportionnel à la mise. |
| **Buckshot Roulette** | Tension face à un adversaire incarné ; objets à double tranchant | La gomme est déjà cet adversaire. La faire **parler et réagir** dans les trois jeux, pas seulement au blackjack. |
| **Getting Over It, Jump King** | La rage est acceptée parce que **l'échec est mérité** et le contrôle parfait | Toute perte doit être **annoncée et contrable**. L'attaque du score invisible (B1) et le 1 000 → 0 (B4) violent cette règle. |
| **WarioWare** | Consigne lisible en une seconde, rythme qui accélère | Chaque mini-jeu avec **un verbe principal** affiché en grand ; une accélération globale du rythme. |
| **Machines « Stacker » d'arcade et pachislot à arrêt manuel** | Adresse **apparente** sur une machine qui reste truquée | Exactement la piste de rééquilibrage de la machine à sous (3.2.4). |

**L'accroche unique de Rage Casino** : *un casino truqué dont le tricheur est un personnage visible, une gomme qu'on peut contrer d'une pichenette, et qui peut effacer jusqu'à ton score.* Aucun des jeux cités ne combine un antagoniste incarné, une parade physique en un bouton et un score lui-même « effaçable ».

### 3.5 Idées pour renforcer l'accroche

1. **Mode 2 joueurs asymétrique : « P2 est la gomme ».** Le joueur 2 déclenche les attaques avec une jauge d'encre limitée, le joueur 1 contre. Cela utilise les deux jeux de commandes de la borne, répond au critère « seul ou à deux », et transforme la rage en rivalité.
2. **Score fantôme** sur l'écran de fin : « Sans la gomme : 1 840. Avec : 184. » Rage immédiate, envie de rejouer, et ça se capture très bien pour la vidéo d'attract.
3. **Final des 20 dernières secondes** : la gomme vise le score, avec une alerte longue et lisible. C'est **le** moment à filmer.
4. **Une seule gomme, une seule personnalité** : mêmes paliers d'humeur, mêmes répliques et même mémoire dans les trois jeux (« Tu m'as déjà fait ça 4 fois… »). Cela règle aussi le doublon de 1.5.
5. **Classement des pires assumé** : y entrer avec un titre (« Ruiné par la gomme ») ; montrer quel jeu a coulé le joueur.
6. **Effacements lisibles** : effacer un chiffre **choisi** (jamais le premier, sauf pendant le final), avec une animation lente que le joueur voit venir.

---

## 4. Conformité au cahier des charges

Les blocages pour la borne viennent en premier.

| # | Exigence | Statut | Preuve | Action |
|---|---|---|---|---|
| 1 | Prefab **AnatidaeInterface dans chaque scène** | **Non conforme : bloquant** | [CODE] Présent seulement dans `InputTester.unity` et `Anatidae Welcome.unity`. Absent de `Casino`, `Slot`, `Roulette`, `Blackjack.unity` (recherche du GUID du prefab). Le prefab contient bien `MenuManager`, `HighscoreManager`, `HighscoreNameInput` et `HighscoreUI`. | L'ajouter **dans les générateurs** `Assets/Editor/Build*.cs` (`PrefabUtility.InstantiatePrefab`), comme le demande `Readme.md`. |
| 2 | **Bouton blanc** : retour au menu Anatidae, immédiat ou maintien ≤ 1,5 s | **Non conforme : bloquant** (code prêt, inactif) | [CODE] `MenuManager.cs:14` (`HeldQuitTime = 1.5`), `:23-27` (bouton `Coin`) ; `Plugin/BackToMenu.jslib` → `http://localhost:3000` ; InputManager : `Coin` = joystick button 8 / Échap | Réglé par l'action 1. Vérifier sur la borne que le bouton blanc envoie bien `Coin` [NON VÉRIFIABLE ici]. |
| 3 | **Retour automatique après 60 s sans action** | **Non conforme : bloquant** | [CODE] `MenuManager.cs:12` (`AfkTime = 60`), jamais présent dans les scènes du jeu. Aggravé par le blocage B2. | Action 1, plus la correction de B2. |
| 4 | **Score enregistré avec un nom de 3 caractères** (HighscoreManager, `GAME_NAME`) | **Non conforme : bloquant** | [CODE] `HighscoreManager.cs:15` : `GameName = "Votre_Nom_De_Jeu_v123"`, jamais modifié. `GameSession.cs:341-342` : saisie conditionnée à un `HighscoreManager` absent. Ni `FetchHighscores` ni `IsHighscore` (obligatoire avant, `HighscoreManager.cs:150-152`). | Donner une valeur à `GameName` au démarrage (= **nom du dossier du build**, `Readme.md`) ; `FetchHighscores` au lancement ; `IsHighscore` puis `ShowHighscoreInput` à la fin ; vérifier la gestion des scores négatifs. |
| 5 | **Scores envoyés au site du jeu**, avec au moins un **back-office de difficulté** | **Non conforme : bloquant** | [CODE] Aucun site dans le dépôt. `ExtradataManager.cs:29`, `55` existe mais n'est pas utilisé. Réglages en dur (`GameSession.cs:13-21`). | Site avec back-office (durée, jetons de départ, agressivité de la gomme, plafonds), lu au démarrage par `GameSession` via `ExtradataManager`. |
| 6 | Build avec **index.html, thumbnail.png, info.json** | **Partiel : bloquant** | [MESURÉ] `index.html` généré (template *Minimal*, canevas 1920×1080). `thumbnail.png` et `info.json` absents du projet **et** du build. Titre « Unity Web Player \| AnatidaeBase », `productName: AnatidaeBase`. | Template WebGL personnalisé (`Assets/WebGLTemplates/<Nom>/`) contenant les deux fichiers, ou une étape après le build. Le format attendu d'`info.json` n'est pas décrit dans `Readme.md` [NON VÉRIFIABLE]. |
| 7 | Export Unity WebGL, fonctionne dans un navigateur | **Conforme** | [MESURÉ] Build en 393 s, 0 erreur, 0 avertissement ; 4 scènes chargées et jouées dans Chrome | — (voir B3 pour l'erreur de console) |
| 8 | 1920×1080 | **Conforme** dans la configuration ; non vérifiable sur la borne | [CODE] `defaultScreenWidth/Height` 1920×1080 ; canevas `index.html` 1920×1080 ; CanvasScaler 1920×1080 (générateurs) ; HUD IMGUI en pixels fixes (`GameSession.cs:361-363`) | Tester sur l'écran de la borne. |
| 9 | Zone morte du joystick | **Conforme** | [CODE] InputManager `dead: 0.1` ; seuil 0,5 avec détection du relâchement : `CasinoCamera.cs:29`, `89-94` ; `Manette.cs:28` ; `SlotMachine.cs:35`, `642-644` ; `Blackjack.cs:99` | — |
| 10 | 1 à 3 boutons | **Conforme** | [CODE] B1/B2/B3 et le joystick (`Blackjack.cs:94-96`, `SlotMachine.cs:33-34`, `Gomme.cs:16`) | — |
| 11 | Parties de 2 à 5 min | **Conforme** | [CODE] `dureePartie = 180` (`GameSession.cs:14`) | La rendre réglable depuis le back-office. |
| 12 | Jouable seul **ou à deux** | **Partiel** | [CODE] Seul : oui. Aucune entrée `P2_*` lue hors `InputTest.cs:40-47`. | À confirmer avec les enseignants (le mode 2 joueurs est-il obligatoire ?). Idée en 3.5 (1). |
| 13 | Simple, compris rapidement | **Partiel** | [CODE] Écrans titre et commandes au blackjack. Beaucoup de systèmes au blackjack ; consignes de la machine à sous et de la roue en petit (`SlotMachine.cs:313`, `Roulette.cs:113`) | Voir 3.1 et section 5. |
| 14 | Difficulté croissante | **Partiel** | [CODE] Rampes locales seulement (3.3) | `GameSession.Progression` et un final. |
| 15 | Vidéo d'attract de 20 s | **Non conforme** (rien de prévu) | [CODE] `Attract.unity` vide (copie de `SampleScene` avec XR Origin) et hors build. `Assets/gomme/*.mp4` (non suivis) = animations de la gomme, pas un attract. | Capturer 20 s d'une partie mise en scène (idée : le final et le « score fantôme »). |
| 16 | Juice et game feel | **Partiel** | [CODE] Blackjack riche : sons procéduraux (`Sons.cs`), jetons volants, confettis (`Blackjack.cs:1515`), miettes (`L1415`), fumée et humeur (`HumeurGomme.cs`). Machine à sous et roue beaucoup plus sobres. | Regrouper les effets du blackjack dans un outil commun aux trois jeux. |

---

## 5. Jouabilité sur la borne

### 5.1 Boutons par écran [CODE]

| Écran | Joystick | B1 | B2 | B3 | Blanc (`Coin`) |
|---|---|---|---|---|---|
| Hub (3 cubes) | ←/→ : cube | Entrer (sur « Jouer ») | Revenir à « Jouer » | — | *inactif* (prefab absent) |
| Salle (3 machines) | ←/→ : machine | Jouer | Sortir | — | *inactif* |
| Machine à sous : mise | ↑/↓ : mise 1/5/10/25 | Lancer | Partir | — | *inactif* |
| Machine à sous : rotation | — | Arrêter un rouleau | — | Pichenette | *inactif* |
| Machine à sous : décalage | ←/→ : rouleau, ↑/↓ : décaler | Valider | — | (pichenette) | *inactif* |
| Machine à sous : quitte ou double | — | Doubler, puis arrêter le curseur | Encaisser | (pichenette) | *inactif* |
| Roue | — | Lancer, arrêter, doubler | Partir ou garder le bonus | Pichenette | *inactif* |
| Blackjack : mise et pari | ↑/↓ : montant | Valider | — | — | *inactif* |
| Blackjack : décision | ↑ : voir la suivante, → : doubler | Carte | Rester | Provoquer, ou pichenette pendant une alerte | *inactif* |

**Remarques :**
- 3 boutons au maximum, toujours les mêmes rôles :
  - B1 = action ;
  - B2 = retour, rester ou encaisser ;
  - B3 = gomme.
  
  C'est **cohérent d'un jeu à l'autre**, c'est un vrai point fort.
- **Joystick** : zone morte de 0,5 avec détection du relâchement (une poussée = un pas). Adapté à un stick d'arcade à micro-switches. Les diagonales ne sont jamais utilisées, tant mieux.
- **Lisibilité des commandes** :
  - au blackjack, une barre en bas d'écran, grande et toujours visible (capture `shot_Blackjack_x1.png`) : bon modèle ;
  - à la machine à sous et à la roue, les commandes sont dans le texte d'info, en sous-titre à 60 % (`SlotMachine.cs:157`, `313`, `Roulette.cs:113`, `123`) ;
  - le HUD commun (chrono, jetons, multiplicateur) est en IMGUI 28 px (`GameSession.cs:361`) : environ 2,6 % de la hauteur d'écran. Petit à la distance d'une borne **[ESTIMÉ]**. Reprendre la taille du HUD du blackjack.
- **Durée de partie** : 180 s, avec un chrono qui ne démarre qu'au premier mini-jeu. Le temps passé à naviguer avant ne compte pas, ensuite si. Bien.

### 5.2 Bouton blanc, inactivité, deux joueurs

| Point | État |
|---|---|
| Bouton blanc | Le code existe dans le kit (maintien 1,5 s), mais il est **absent du jeu**. Aujourd'hui, **impossible de quitter** Rage Casino depuis la borne. |
| 60 s d'inactivité | Absent. **La borne reste dans le jeu indéfiniment** si un joueur part, et jusqu'à environ 3 min en cas de blocage (B2). |
| 2 joueurs | Absent (voir 3.5, idée 1). |

### 5.3 Ce qui empêche aujourd'hui de lancer le jeu sur la borne

1. **Aucune sortie** : ni bouton blanc ni retour automatique (prefab AnatidaeInterface absent). C'est rédhibitoire pour une borne en libre accès.
2. **`GameName` non défini** : les scores iraient vers « Votre_Nom_De_Jeu_v123 », qui ne correspond à aucun dossier, et la saisie du nom n'est jamais appelée.
3. **Build incomplet** : `thumbnail.png` et `info.json` manquent ; le nom du produit et le titre de la page sont « AnatidaeBase ».
4. **Pas de site ni de back-office.**
5. **Blocage de fin de partie (B2)**, qui pourrait immobiliser la borne environ 3 minutes.

Ce qui **ne bloque pas** mais doit être fait avant la démo : le blackjack à environ 20 FPS sur un processeur 4 fois plus lent [MESURÉ], la compression désactivée (38 Mo à charger), l'erreur `CapsuleCollider` en boucle (B3) et le déséquilibre de la machine à sous.

---

## 6. Synthèse : les 10 actions prioritaires

Effort **[ESTIMÉ]** : petit (moins d'une demi-journée), moyen (1 à 3 jours), gros (plus de 3 jours).

| # | Priorité | Action | Effort | Références |
|---|---|---|---|---|
| 1 | **Bloquant** | Ajouter le prefab **AnatidaeInterface dans chaque scène, via les générateurs**, et donner sa valeur à **`HighscoreManager.GameName`** (= nom du dossier du build). Cela rétablit le bouton blanc, le retour après 60 s et la saisie du nom. | Petit | `Assets/Editor/Build*.cs`, `HighscoreManager.cs:15`, `Readme.md` |
| 2 | **Bloquant** | Corriger le **blocage de fin de partie** : refuser l'entrée dans une machine si la session est finie, faire revenir au hub un mini-jeu qui trouve une session finie, laisser finir la main en cours. | Petit | `CasinoCamera.cs:157-161`, `SlotMachine.cs:111`, `Roulette.cs:68`, `Blackjack.cs:258`, `GameSession.cs:328-343` |
| 3 | **Bloquant** | Corriger **le double composant gomme** : `RequireComponent(typeof(GommeBlackjack))`, régénérer `Blackjack.unity`, et faire viser à `TenterAttaqueScore` la gomme de la scène via une interface commune. | Petit | `HumeurGomme.cs:12`, `GameSession.cs:163-174` |
| 4 | **Bloquant** | **Classements meilleurs et pires** dans le hub, plus **envoi des scores** (`FetchHighscores` → `IsHighscore` → `ShowHighscoreInput`) ; valider les scores négatifs avec le serveur. | Moyen | `Casino.unity` (« TODO classement »), `GameSession.cs:341-342` |
| 5 | **Bloquant** | **Site et back-office de difficulté** (durée, jetons de départ, agressivité de la gomme), lus au démarrage via `ExtradataManager`. | Gros | `ExtradataManager.cs`, `GameSession.cs:13-21` |
| 6 | **Bloquant** | **Livrables du build** : template WebGL avec `thumbnail.png` et `info.json`, nom du produit, titre de la page, retrait d'`InputTester` du build. | Petit | `ProjectSettings.asset`, `EditorBuildSettings.asset` |
| 7 | **Important** | **Rééquilibrer** : multiplicateur sur le gain net ; pari payé seulement si la gomme efface ; chance d'attaque plafonnée ; machine à sous revue en profondeur (glissement, gains, multiplicateur) ; effacement de chiffre jamais vers 0 hors du final. | Moyen | `Blackjack.cs:280`, `703`, `866` ; `SlotMachine.cs:59`, `242`, `329` ; `GameSession.cs:177-186` ; section 3.2 |
| 8 | **Important** | **Performance du blackjack** : une seule lumière temps réel et des ombres simples, matériaux partagés et instancing, réserve d'objets pour les cartes, jetons et fumée, batching statique. Objectif : moins de 150 draw calls et 60 FPS à 4x. | Moyen | Section 2.1 ; `BuildMiniJeuxScenes.cs`, `Blackjack.cs:1150-1217`, `PileJetons.cs:106-150`, `HumeurGomme.cs:236-270` |
| 9 | **Important** | **Réglages du build WebGL** : compression gzip avec *fallback*, splash désactivé, paquets et modules inutiles retirés, `link.xml` pour `CapsuleCollider`, stripping Medium, niveau de qualité « Borne ». | Petit | Section 2.5 |
| 10 | **Bonus** | **Renforcer l'accroche** : `GameSession.Progression` et un final des 20 dernières secondes, « score fantôme » à l'écran de fin, une seule gomme pour les trois jeux, effets du blackjack étendus à la machine à sous et à la roue, vidéo d'attract de 20 s ; mode 2 joueurs « P2 = la gomme » si le temps le permet. | Moyen à gros | Sections 3.3 à 3.5 |

---

## Annexe : méthode et fichiers d'audit

**Ce qui a été fait :**
- **Lecture complète** : `Readme.md`, `Assets/Anatidae/Scripts/*`, `Assets/Scripts/**`, `Assets/Editor/*`, le YAML des scènes (comptage des composants, recherche des GUID) et les `ProjectSettings`.
- **Copie du projet** dans un dossier temporaire (`robocopy`), hors du dépôt. Deux scripts d'audit y ont été ajoutés **dans la copie uniquement**. L'éditeur Unity ouvert sur le projet d'origine n'a pas été touché.
- **Build WebGL** en ligne de commande depuis la copie : `unity build … --execute-method AuditWebGLBuild.Build`. Résultat : réussi en 393 s, 0 erreur, 0 avertissement.
- **Mesures dans Chrome** avec Playwright et la limitation CPU par CDP (section 2.2), puis recompression gzip et Brotli avec Node `zlib` (section 2.3).
- **Simulations Monte-Carlo** en Python pur (section 3.2).

**Fichiers de travail.** Ils sont copiés dans `Docs/audit/`, **non versionné** (exclu par `.git/info/exclude`) : ce dossier n'existe que sur le poste qui a fait l'audit. Pour les autres membres du groupe, il faut le demander ou le partager à part.

| Fichier (dans `Docs/audit/`) | Rôle |
|---|---|
| `unity/Assets/Editor/AuditWebGLBuild.cs` | Build WebGL et rapport de taille |
| `unity/Assets/Scripts/AuditBoot.cs` | `?scene=Nom` dans l'URL et mesures dans la console (FPS, draw calls…) |
| `pw/serve.js` | Serveur statique local |
| `pw/measure.js` | Mesure 1x/4x/6x par scène (`node measure.js 8765 1 mesures.json`) |
| `pw/mesures.json` | Mesures brutes « avant » (tableau 2.2) |
| `pw/shot_*_x1.png` | Captures de fin de mesure |
| `sim/sim.py`, `sim/resultats.json` | Simulation (`python sim.py 4000 resultats.json`) et résultats bruts |
| `WebGLBuild/` | Le build « avant » mesuré dans ce rapport, à re-mesurer si besoin |
| `WebGLBuild_report.txt`, `build.log` | Rapport de build (fichiers et assets les plus lourds) et journal Unity |

**Refaire les mêmes mesures après les optimisations (avant / après) :**

1. Copier le projet dans un dossier **hors du dépôt**, sans `Library/` qui se reconstruit. Y ajouter les deux scripts de `Docs/audit/unity/Assets/`, aux mêmes chemins. **Ne jamais les mettre dans le vrai projet** : `AuditBoot` change de scène selon l'URL et écrit dans la console.
2. Faire le build :
   `unity build <copie> --target WebGL --execute-method AuditWebGLBuild.Build --output-path <sortie> --log-file <sortie>.log --non-interactive`
3. Dans `Docs/audit/pw/` (la première fois : `npm install`, qui installe `playwright-core` ; il faut Chrome installé) :
   `node serve.js <sortie> 8765`, puis dans un autre terminal `node measure.js 8765 1 mesures_apres.json`.
4. Comparer `mesures_apres.json` avec `mesures.json`. Mêmes scènes, mêmes appuis automatiques, mêmes limitations : seul le build change. Pour que la comparaison tienne, mesurer sur la même machine.
