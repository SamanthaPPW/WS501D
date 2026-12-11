# Changer l'adresse et la clé du site

Le jeu envoie ses parties au site et y lit ses réglages. L'adresse et la clé sont dans un fichier texte, **`config.json`**.
Pas besoin d'Unity ni de refaire le build.

## Sur la borne (le cas normal)

1. Ouvrir le dossier du jeu sur la borne, celui qui contient `index.html`. `config.json` est juste à côté.
2. Modifier les deux valeurs, entre les guillemets :

   ```json
   {
     "siteUrl": "https://adresse-du-site.fr",
     "cleJeu": "la-cle-du-jeu"
   }
   ```

3. Enregistrer, puis relancer le jeu (ou recharger la page).

| Valeur | Quoi mettre | Par défaut |
|---|---|---|
| `siteUrl` | adresse du site, avec `http://` ou `https://`, sans page derrière | `http://localhost:4000` |
| `cleJeu` | exactement la valeur de `GAME_KEY` sur le serveur du site ; vide si le serveur n'en a pas | vide |

`localhost` désigne **l'ordinateur de la borne** : la valeur par défaut ne marche que si le site tourne sur cette machine.
Dès que le site est hébergé ailleurs (VPS), il faut mettre son adresse publique.

## À savoir

- **Un nouveau build remet `config.json` à ses valeurs d'origine.** Refaire la modification ensuite, ou changer une fois pour
  toutes l'adresse dans `Assets/WebGLTemplates/RageCasino/config.json` (le fichier recopié dans chaque build).
- **Ne pas mettre la vraie clé dans le projet** : elle partirait sur GitHub. La mettre seulement dans le fichier du build.
- La clé reste lisible par quelqu'un qui fouille le jeu : elle évite les envois au hasard, rien de plus. Ne jamais y mettre
  la clé administrateur du site (`ADMIN_KEY`).
- Fichier absent ou mal écrit : le jeu prend les valeurs par défaut. Site injoignable : le jeu marche quand même, sans envoyer les parties.

## Vérifier

Ouvrir le jeu, appuyer sur F12, onglet Console :

- `SiteConfig : site = https://... , avec clé` : le fichier est bien lu (la clé n'est jamais affichée) ;
- `config.json illisible` : une virgule ou un guillemet manque ;
- `GameConfig : réglages indisponibles` ou `SiteStats : envoi impossible` : l'adresse est fausse ou le site est arrêté.

**Une clé fausse ne donne aucun message** : le proxy de la borne ne transmet pas le refus du site. Si la console est propre
mais que les parties n'arrivent pas, comparer `cleJeu` et `GAME_KEY`.

Dernier contrôle : jouer une partie jusqu'au bout, elle doit apparaître sur le site.
