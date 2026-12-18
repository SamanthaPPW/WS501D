using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Fichiers de la créa (Assets/Art) :
//   - réglages d'import automatiques (sprites, sons) ;
//   - catalogue Assets/Resources/CatalogueArt.asset tenu à jour tout seul (c'est lui que le jeu lit, voir Art.cs) ;
//   - menu Tools > Art : vérifier ce qui manque, poser / retirer des images de test.
// La liste des fichiers attendus est ici ; Assets/Art/LISEZMOI.md en est la version pour les créas.
public class ArtEditor : AssetPostprocessor
{
    const string Dossier = "Assets/Art/";
    const string cheminCatalogue = "Assets/Resources/CatalogueArt.asset";
    const string listeTests = Dossier + ".images_de_test.txt";

    class Attendu
    {
        public readonly string chemin, ou;
        public readonly int l, h;
        public Attendu(string chemin, int l, int h, string ou) { this.chemin = chemin; this.l = l; this.h = h; this.ou = ou; }
        // Taille de l'image de test : plus petite que la vraie, multiple de 4
        public int LTest => Mathf.Max(32, l / 4) / 4 * 4;
        public int HTest => Mathf.Max(32, h / 4) / 4 * 4;
        public string Png => Dossier + chemin + ".png";
    }

    static readonly Attendu[] images =
    {
        new Attendu("Gomme/normale", 440, 580, "gomme au repos, dans les trois jeux"),
        new Attendu("Gomme/alerte", 440, 580, "elle va attaquer (tremble)"),
        new Attendu("Gomme/frappe", 440, 580, "elle efface"),
        new Attendu("Gomme/aie", 440, 580, "pichenette reçue"),
        new Attendu("Gomme/calme", 440, 580, "blackjack, humeur 1"),
        new Attendu("Gomme/agacee", 440, 580, "blackjack, humeur 2"),
        new Attendu("Gomme/enervee", 440, 580, "blackjack, humeur 3"),
        new Attendu("Gomme/furieuse", 440, 580, "blackjack, humeur 4"),
        new Attendu("Croupier/repos", 600, 480, "croupier du blackjack (obligatoire pour les autres poses)"),
        new Attendu("Croupier/saluer", 600, 480, "arrivée du joueur"),
        new Attendu("Croupier/inviter", 600, 480, "phase de mise"),
        new Attendu("Croupier/distribuer", 600, 480, "il donne les cartes"),
        new Attendu("Croupier/atontour", 600, 480, "au joueur de décider"),
        new Attendu("Croupier/jouer", 600, 480, "il tire ses cartes"),
        new Attendu("Croupier/refuser", 600, 480, "action impossible"),
        new Attendu("Croupier/stop", 600, 480, "temps écoulé"),
        new Attendu("Croupier/paie", 600, 480, "le joueur gagne"),
        new Attendu("Croupier/ramasse", 600, 480, "le joueur perd"),
        new Attendu("Croupier/egalite", 600, 480, "égalité"),
        new Attendu("Croupier/bust", 600, 480, "le joueur dépasse 21"),
        new Attendu("Croupier/blackjack", 600, 480, "le joueur fait blackjack"),
        new Attendu("Cartes/dos", 320, 448, "dos des cartes"),
        new Attendu("Cartes/face", 320, 448, "fond des cartes (le jeu écrit la valeur dessus)"),
        new Attendu("Jetons/jeton", 128, 128, "jetons qui volent (le jeu les colore)"),
        new Attendu("Symboles/sept", 256, 128, "rouleaux de la machine à sous"),
        new Attendu("Symboles/cerise", 256, 256, "rouleaux de la machine à sous"),
        new Attendu("Symboles/pomme", 256, 256, "rouleaux de la machine à sous"),
        new Attendu("Symboles/orange", 256, 256, "rouleaux de la machine à sous"),
        new Attendu("Symboles/bombe", 256, 256, "rouleaux de la machine à sous : le piège (perte immédiate)"),
        new Attendu("Symboles/efface", 256, 128, "symbole effacé par la gomme"),
        new Attendu("Decors/facade", 1920, 1080, "façade du casino, derrière le hub"),
        new Attendu("Decors/salle", 1920, 600, "mur du fond de la salle"),
        new Attendu("Decors/machine_slot", 600, 900, "la machine à sous, dans la salle"),
        new Attendu("Decors/machine_roulette", 600, 900, "la roue, dans la salle"),
        new Attendu("Decors/machine_blackjack", 600, 900, "la table de blackjack, dans la salle"),
        new Attendu("Decors/fond_slot", 1920, 1080, "fond plein écran de la machine à sous"),
        new Attendu("Decors/fond_roulette", 1920, 1080, "fond plein écran de la roue"),
        new Attendu("Decors/fond_blackjack", 1920, 1080, "fond plein écran du blackjack"),
        new Attendu("Decors/machine", 1128, 936, "corps de la machine à sous, autour des rouleaux"),
        new Attendu("Decors/tuto_slot", 2048, 496, "bandeau du tuto de la machine à sous (titre, zone orange, personnage)"),
        new Attendu("Decors/plateau_roue", 1024, 1024, "panneau derrière la roue"),
        new Attendu("Decors/table_blackjack", 1400, 976, "table de blackjack vue de dessus"),
        new Attendu("UI/titre", 1400, 400, "logo CASI-NO! (démonstration)"),
        new Attendu("UI/qrcode", 1024, 1024, "QR code du site, sur le hub et l'écran de fin"),
        new Attendu("UI/panneau_jetons", 1024, 345, "machine à sous : panneau des jetons, en haut à gauche"),
        new Attendu("UI/panneau_temps", 1024, 345, "machine à sous : panneau du temps, en haut à droite"),
        new Attendu("UI/panneau_combo", 1024, 321, "machine à sous : panneau du combo"),
        new Attendu("UI/tableau_gains", 924, 1024, "machine à sous : table des gains (les fruits sont posés dessus)"),
        new Attendu("UI/gagne_1", 1024, 345, "machine à sous : bandeau GAGNÉ (lumières 1)"),
        new Attendu("UI/gagne_2", 1024, 345, "machine à sous : bandeau GAGNÉ (lumières 2)"),
        new Attendu("UI/perdu_1", 1024, 345, "machine à sous : bandeau PERDU (lumières 1)"),
        new Attendu("UI/perdu_2", 1024, 345, "machine à sous : bandeau PERDU (lumières 2)"),
        new Attendu("UI/rembourse_1", 1024, 345, "machine à sous : bandeau REMBOURSÉ (lumières 1)"),
        new Attendu("UI/rembourse_2", 1024, 345, "machine à sous : bandeau REMBOURSÉ (lumières 2)"),
        new Attendu("Roue/roue", 1024, 1024, "la roue de 46 cases, cases BLANCHES (le jeu les colore), 1re case en haut"),
        new Attendu("Roue/speciale", 128, 128, "visuel posé sur les 4 cases SPÉCIALES"),
        new Attendu("Roue/fleche", 256, 128, "fine flèche à droite de la roue, pointe à GAUCHE"),
        new Attendu("Tuto/slot", 2048, 704, "bande TUTO MACHINE À SOUS (perso costumé à droite)"),
        new Attendu("Tuto/roulette", 2048, 704, "bande TUTO ROUE (perso costumé à droite)"),
        new Attendu("Tuto/blackjack", 2048, 704, "bande TUTO BLACKJACK (perso costumé à droite)"),
        new Attendu("Tuto/perso_slot", 300, 400, "facultatif : perso seul du tuto machine à sous"),
        new Attendu("Tuto/perso_roulette", 300, 400, "facultatif : perso seul du tuto roue"),
        new Attendu("Tuto/perso_blackjack", 300, 400, "facultatif : perso seul du tuto blackjack"),
    };

    static readonly Attendu[] sequences =
    {
        new Attendu("Gomme/Animations/calme", 440, 580, "boucle de repos, humeur 1"),
        new Attendu("Gomme/Animations/agacee", 440, 580, "boucle de repos, humeur 2"),
        new Attendu("Gomme/Animations/enervee", 440, 580, "boucle de repos, humeur 3"),
        new Attendu("Gomme/Animations/furieuse", 440, 580, "boucle de repos, humeur 4"),
        new Attendu("Gomme/Animations/montee", 440, 580, "calme vers énervée, d'un coup"),
        new Attendu("Gomme/Animations/montee_agacee", 440, 580, "calme vers agacée"),
        new Attendu("Gomme/Animations/montee_enervee", 440, 580, "agacée vers énervée"),
        new Attendu("Gomme/Animations/retour", 440, 580, "énervée vers calme"),
        new Attendu("Gomme/Animations/retour_agacee", 440, 580, "agacée vers calme"),
        new Attendu("Gomme/Animations/attaque", 440, 580, "elle efface"),
        new Attendu("Gomme/Animations/pichenette", 440, 580, "pichenette reçue"),
        new Attendu("Effets/etoile", 320, 320, "étoile d'impact"),
        new Attendu("Effets/pichenette", 480, 360, "la main qui donne la pichenette"),
    };

    static bool EstArt(string chemin) => chemin.StartsWith(Dossier);
    static bool EstImage(string chemin) => new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(chemin).ToLowerInvariant());
    static bool EstSon(string chemin) => new[] { ".wav", ".ogg", ".mp3" }.Contains(Path.GetExtension(chemin).ToLowerInvariant());

    // "Assets/Art/Gomme/Agacée.png" -> "gomme/agacee" (majuscules et accents tolérés)
    static string Cle(string chemin)
    {
        string s = EstArt(chemin) ? chemin.Substring(Dossier.Length) : chemin;
        if (EstImage(s) || EstSon(s)) s = s.Substring(0, s.Length - Path.GetExtension(s).Length);
        StringBuilder b = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD))
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) b.Append(c);
        return b.ToString().ToLowerInvariant().Trim();
    }

    // ---------- Import ----------

    void OnPreprocessTexture()
    {
        if (!EstArt(assetPath)) return;
        TextureImporter t = (TextureImporter)assetImporter;
        t.textureType = TextureImporterType.Sprite;
        t.spriteImportMode = SpriteImportMode.Single;
        t.spritePixelsPerUnit = 100f;
        t.mipmapEnabled = false;
        t.isReadable = false;
        t.alphaIsTransparency = true;
        t.wrapMode = TextureWrapMode.Clamp;
        t.maxTextureSize = assetPath.StartsWith(Dossier + "Decors/") || assetPath.StartsWith(Dossier + "Tuto/") ? 2048 : 1024;
        t.textureCompression = TextureImporterCompression.Compressed;
        t.filterMode = FilterMode.Bilinear;
        if (Cle(assetPath) == "ui/qrcode")
        {
            // Le QR code doit rester scannable : carrés nets (pas de filtre), aucune perte (pas de compression)
            t.filterMode = FilterMode.Point;
            t.textureCompression = TextureImporterCompression.Uncompressed;
        }
        TextureImporterSettings r = new TextureImporterSettings();
        t.ReadTextureSettings(r);
        r.spriteMeshType = SpriteMeshType.FullRect;
        r.spriteAlignment = (int)SpriteAlignment.Center;
        t.SetTextureSettings(r);
    }

    void OnPreprocessAudio()
    {
        if (!EstArt(assetPath)) return;
        AudioImporter a = (AudioImporter)assetImporter;
        AudioImporterSampleSettings s = a.defaultSampleSettings;
        s.loadType = assetPath.StartsWith(Dossier + "Musique/") ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.6f;
        a.defaultSampleSettings = s;
    }

    static void OnPostprocessAllAssets(string[] importes, string[] supprimes, string[] deplaces, string[] anciens)
    {
        if (importes.Concat(supprimes).Concat(deplaces).Concat(anciens).Any(EstArt))
            EditorApplication.delayCall += () => Cataloguer();
    }

    class AvantBuild : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Cataloguer();
    }

    // ---------- Catalogue ----------

    // Reconstruit le catalogue ; rend les fichiers dont le nom n'est pas reconnu
    static List<string> Cataloguer()
    {
        List<string> inconnus = new List<string>();
        if (!AssetDatabase.IsValidFolder(Dossier.TrimEnd('/'))) return inconnus;
        HashSet<string> clesImages = new HashSet<string>(images.Select(a => Cle(a.chemin)));
        HashSet<string> clesSequences = new HashSet<string>(sequences.Select(a => Cle(a.chemin)));
        HashSet<string> clesSons = new HashSet<string>(System.Enum.GetNames(typeof(Son)).Select(Cle));

        var img = new SortedDictionary<string, Sprite>(System.StringComparer.Ordinal);
        var seq = new SortedDictionary<string, List<string>>(System.StringComparer.Ordinal);
        var sons = new SortedDictionary<string, AudioClip>(System.StringComparer.Ordinal);
        AudioClip musique = null;

        IEnumerable<string> fichiers = AssetDatabase.FindAssets("", new[] { Dossier.TrimEnd('/') })
            .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, System.StringComparer.OrdinalIgnoreCase);
        foreach (string f in fichiers)
        {
            string cle = Cle(f);
            int barre = cle.LastIndexOf('/');
            string parent = barre > 0 ? cle.Substring(0, barre) : "", nom = cle.Substring(barre + 1);
            if (EstImage(f))
            {
                if (clesImages.Contains(cle))
                {
                    // png et jpg du même nom : le png gagne
                    if (!img.ContainsKey(cle) || f.ToLowerInvariant().EndsWith(".png")) img[cle] = AssetDatabase.LoadAssetAtPath<Sprite>(f);
                }
                else if (clesSequences.Contains(parent))
                {
                    if (!seq.ContainsKey(parent)) seq[parent] = new List<string>();
                    seq[parent].Add(f);
                }
                else inconnus.Add(f);
            }
            else if (EstSon(f))
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(f);
                if (parent == "musique") { if (musique == null || nom == "ambiance") musique = clip; }
                else if (parent == "sons" && clesSons.Contains(nom)) sons[nom] = clip;
                else inconnus.Add(f);
            }
            else if (!AssetDatabase.IsValidFolder(f) && !f.EndsWith(".md") && !f.EndsWith(".txt")) inconnus.Add(f);
        }

        CatalogueArt neuf = ScriptableObject.CreateInstance<CatalogueArt>();
        foreach (var kv in img) neuf.images.Add(new CatalogueArt.Image { cle = kv.Key, sprite = kv.Value });
        foreach (var kv in seq)
            neuf.sequences.Add(new CatalogueArt.Sequence
            {
                cle = kv.Key,
                images = kv.Value.OrderBy(Numero).ThenBy(p => p, System.StringComparer.OrdinalIgnoreCase)
                                 .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s != null).ToArray(),
                opaque = AssetImporter.GetAtPath(kv.Value[0]) is TextureImporter t && !t.DoesSourceTextureHaveAlpha()
            });
        foreach (var kv in sons) neuf.sons.Add(new CatalogueArt.Audio { cle = kv.Key, clip = kv.Value });
        neuf.musique = musique;

        CatalogueArt actuel = AssetDatabase.LoadAssetAtPath<CatalogueArt>(cheminCatalogue);
        if (actuel == null) AssetDatabase.CreateAsset(neuf, cheminCatalogue);
        else
        {
            neuf.name = actuel.name;
            if (EditorJsonUtility.ToJson(actuel) != EditorJsonUtility.ToJson(neuf))   // rien d'écrit si rien n'a changé
            {
                EditorUtility.CopySerialized(neuf, actuel);
                EditorUtility.SetDirty(actuel);
                AssetDatabase.SaveAssetIfDirty(actuel);
            }
            Object.DestroyImmediate(neuf);
        }
        return inconnus;
    }

    // Dernier nombre du nom : "gomme_2.png" passe avant "gomme_10.png"
    static int Numero(string chemin)
    {
        var m = System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(chemin), @"(\d{1,8})\D*$");
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    // ---------- Menus ----------

    [MenuItem("Tools/Art/Vérifier les visuels")]
    public static void Verifier()
    {
        List<string> inconnus = Cataloguer();
        CatalogueArt c = AssetDatabase.LoadAssetAtPath<CatalogueArt>(cheminCatalogue);
        StringBuilder b = new StringBuilder();
        int presents = 0, total = 0;

        void Ligne(bool present, string quoi, string detail)
        {
            total++;
            if (present) presents++;
            b.AppendLine((present ? "[OK]       " : "[manquant] ") + quoi + "   " + detail);
        }

        b.AppendLine("--- IMAGES ---");
        foreach (Attendu a in images)
        {
            CatalogueArt.Image i = c.images.Find(x => x.cle == Cle(a.chemin));
            string remarque = "";
            if (i != null && i.sprite != null && (i.sprite.texture.width % 4 != 0 || i.sprite.texture.height % 4 != 0))
                remarque = $"  (attention : {i.sprite.texture.width}x{i.sprite.texture.height}, à arrondir à un multiple de 4, sinon l'image pèse 4 fois plus)";
            Ligne(i != null, a.chemin + ".png", $"{a.l}x{a.h} : {a.ou}{remarque}");
        }
        b.AppendLine().AppendLine("--- ANIMATIONS (dossiers d'images numérotées) ---");
        foreach (Attendu a in sequences)
        {
            CatalogueArt.Sequence q = c.sequences.Find(x => x.cle == Cle(a.chemin));
            Ligne(q != null, a.chemin + "/", q != null ? q.images.Length + " images : " + a.ou : a.ou);
        }
        b.AppendLine().AppendLine("--- SONS ---");
        foreach (string s in System.Enum.GetNames(typeof(Son)))
            Ligne(c.sons.Exists(x => x.cle == Cle(s)), "Sons/" + s + ".wav", "");
        b.AppendLine().AppendLine("--- MUSIQUE ---");
        Ligne(c.musique != null, "Musique/ambiance.ogg", c.musique != null ? c.musique.name : "(beat généré à la place)");
        if (inconnus.Count > 0)
        {
            b.AppendLine().AppendLine("--- FICHIERS NON RECONNUS (mal nommés ou mal rangés : ignorés par le jeu) ---");
            foreach (string f in inconnus) b.AppendLine("[?] " + f);
        }
        string resume = $"{presents} présents sur {total}, {inconnus.Count} fichier(s) non reconnu(s).";
        Debug.Log("VISUELS ET SONS : " + resume + "\n\n" + b);
        if (inconnus.Count > 0) Debug.LogWarning("Fichiers d'Assets/Art non reconnus : " + string.Join(", ", inconnus));
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Visuels et sons", resume + "\n\nLe détail est dans la Console (cliquer sur la ligne).", "OK");
    }

    // Une image de test (damier coloré) pour chaque image manquante : vérifier où chacune apparaît, sans la créa
    [MenuItem("Tools/Art/Poser des images de test (là où il en manque)")]
    public static void PoserTests()
    {
        Cataloguer();
        CatalogueArt c = AssetDatabase.LoadAssetAtPath<CatalogueArt>(cheminCatalogue);
        List<string> faits = File.Exists(listeTests) ? File.ReadAllLines(listeTests).ToList() : new List<string>();
        for (int n = 0; n < images.Length; n++)
        {
            Attendu a = images[n];
            if (c.images.Exists(x => x.cle == Cle(a.chemin)) || File.Exists(a.Png)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(a.Png));
            int l = a.LTest, h = a.HTest;
            Color clair = Color.HSVToRGB(n * 0.618f % 1f, 0.6f, 0.95f), fonce = Color.HSVToRGB(n * 0.618f % 1f, 0.8f, 0.55f);
            Texture2D t = new Texture2D(l, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < l; x++)
                    t.SetPixel(x, y, x < 3 || y < 3 || x >= l - 3 || y >= h - 3 ? Color.white : (x / 12 + y / 12) % 2 == 0 ? clair : fonce);
            t.Apply();
            File.WriteAllBytes(a.Png, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            faits.Add(a.Png);
        }
        File.WriteAllLines(listeTests, faits);
        AssetDatabase.Refresh();
        Cataloguer();
        Debug.Log(faits.Count + " images de test en place. À retirer avant de commiter : Tools > Art > Retirer les images de test.");
    }

    [MenuItem("Tools/Art/Retirer les images de test")]
    public static void RetirerTests()
    {
        if (!File.Exists(listeTests)) { Debug.Log("Aucune image de test à retirer."); return; }
        int n = 0, gardes = 0;
        foreach (string f in File.ReadAllLines(listeTests))
        {
            Attendu a = images.FirstOrDefault(x => x.Png == f);
            if (a == null || !File.Exists(f)) continue;
            // Remplacée entre-temps par une vraie image de la créa (autre taille que le test) : on la garde
            Texture2D t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(f));
            bool test = t.width == a.LTest && t.height == a.HTest;
            Object.DestroyImmediate(t);
            if (!test) { gardes++; continue; }
            if (AssetDatabase.DeleteAsset(f)) n++;
        }
        File.Delete(listeTests);
        Cataloguer();
        Debug.Log($"{n} images de test retirées" + (gardes > 0 ? $", {gardes} gardée(s) car remplacées par de vraies images." : "."));
    }
}
