using System.Collections.Generic;

namespace LaisseLeLisse
{
    /// <summary>The few words the app shows (spec §3.8: hints, overlay, title card).</summary>
    public static class Strings
    {
        static readonly Dictionary<string, (string fr, string en)> Table = new Dictionary<string, (string, string)>
        {
            { "keep", ("Garder", "Keep it") },
            { "putback", ("Reposer", "Put back") },
            { "backinbag", ("Remettre dans la besace", "Back in the bag") },   // a kept pebble in hand (plan 13)
            { "ontosand", ("Poser sur le sable", "Onto the sand") },
            { "emptybag", ("Maintenir {0} : vider la besace", "Hold {0}: empty the bag") },   // a format: {0} is the bag's key or button (ControlWords.Bag); the open bag, the hand empty (plan 13)
            { "title", ("Laisse-le lisse", "Laisse-le lisse") },
            { "beach.greve", ("La grève du soir", "The evening shore") },
            { "beach.crique", ("La crique au môle", "The breakwater cove") },
            { "beach.grande", ("La grande plage", "The big beach") },
            { "beach.nuit", ("La mer de lait", "The milky sea") },
            { "language", ("English", "Français") },        // the switch names the other language
            { "hand.right", ("Main droite", "Right hand") },
            { "hand.left", ("Main gauche", "Left hand") },
            { "picture", ("Image : {0} lignes", "Picture: {0} lines") },   // a format: {0} is the line count (plan 28)
            { "quit", ("Quitter", "Quit") },
            { "overlay.hint", ("{0} pour fermer", "{0} to close") },   // a format: {0} is the menu's key or button (ControlWords.Menu)
            { "overlay.hint.pad", ("{0} : valider · {1} : fermer", "{0}: select · {1}: close") },   // a format over the controller's south and east names, while the menu shows (plan 26c)
            { "overlay.hint.pad.list", ("{0} : retour", "{0}: back") },   // a format over its east name, while the list of the controls shows
            { "controls", ("Contrôles", "Controls") },   // the menu's button, and the list's title (plan 26b)
            { "back", ("Retour", "Back") },
            { "key.escape", ("Échap", "Escape") },
            // The list of the controls (plan 26b). "help.X" is what one does; "help.X.kb" and "help.X.pad" are with what, for the mouse and keyboard and for a controller.
            // The pad's lines are formats over the controller's own names: {0} south, {1} east, {2} north, {3} west, {4} start, {5} select, {6} left shoulder, {7} right shoulder (ControlWords.Help).
            // Each "what" is at most 28 characters and each "with" at most 44, so that two columns fit a 1920 px canvas at 24 px.
            { "help.point", ("Déplacer le pointeur", "Move the pointer") },
            { "help.point.pad", ("Stick gauche", "Left stick") },
            { "help.pick", ("Prendre une chose", "Pick something up") },
            { "help.pick.kb", ("Clic gauche", "Left click") },
            { "help.pick.pad", ("{0} sur la chose", "{0} on the thing") },
            { "help.turn", ("La faire tourner", "Turn it") },
            { "help.turn.kb", ("Bouger la souris", "Move the mouse") },
            { "help.turn.pad", ("Stick gauche, la chose en main", "Left stick, the thing in hand") },
            { "help.polish", ("La polir", "Polish it") },
            { "help.polish.kb", ("Clic gauche, va-et-vient", "Left button, back and forth") },
            { "help.polish.pad", ("Stick droit, va-et-vient", "Right stick, back and forth") },
            { "help.lick", ("La lécher", "Lick it") },
            { "help.lick.kb", ("Clic gauche, tirer vers le bas", "Left button, pull down") },
            { "help.lick.pad", ("Stick droit, tirer vers le bas", "Right stick, pull down") },
            { "help.throw", ("La lancer", "Throw it") },
            { "help.throw.kb", ("Clic gauche, balayer et lâcher", "Left button, sweep and let go") },
            { "help.throw.pad", ("{2}, maintenu pour lancer fort", "{2}, held to throw hard") },
            { "help.keep", ("Garder", "Keep it") },
            { "help.keep.kb", ("K", "K") },
            { "help.keep.pad", ("{3}", "{3}") },
            { "help.putback", ("Reposer", "Put back") },
            { "help.putback.kb", ("R", "R") },
            { "help.putback.pad", ("{0}", "{0}") },
            { "help.carry", ("La déplacer, puis la poser", "Carry it, then set it down") },
            { "help.carry.kb", ("Maintenir R, bouger la souris", "Hold R, move the mouse") },
            { "help.carry.pad", ("Maintenir {0}, stick gauche", "Hold {0}, left stick") },
            { "help.bag", ("Ouvrir la besace", "Open the bag") },
            { "help.bag.kb", ("B, ou clic sur la besace", "B, or click the bag") },
            { "help.bag.pad", ("{1}, ou {0} sur la besace", "{1}, or {0} on the bag") },
            { "help.tip", ("Vider la besace", "Empty the bag") },
            { "help.tip.kb", ("Besace ouverte : maintenir B", "Bag open: hold B") },
            { "help.tip.pad", ("Besace ouverte : maintenir {1}", "Bag open: hold {1}") },
            { "help.lie", ("S’allonger", "Lie down") },
            { "help.lie.kb", ("L, encore pour se relever", "L, again to sit up") },
            { "help.lie.pad", ("{6}, encore pour se relever", "{6}, again to sit up") },
            { "help.postcard", ("Carte postale", "Postcard") },
            { "help.postcard.kb", ("P", "P") },
            { "help.postcard.pad", ("{7}", "{7}") },
            { "help.beach", ("Changer de plage", "Change beach") },
            { "help.beach.kb", ("1, 2, 3, 4", "1, 2, 3, 4") },
            { "help.beach.pad", ("Croix : haut, droite, bas, gauche", "D-pad: up, right, down, left") },
            { "help.menu", ("Menu", "Menu") },
            { "help.menu.kb", ("Échap, ou clic droit maintenu", "Escape, or hold the right button") },
            { "help.menu.pad", ("{4}, ou {5} maintenu", "{4}, or hold {5}") },
            // The one number the app says (plan 18b): skips of a thrown stone and the best ever, said when a stone sinks and at no other time.
            { "skips.thrown", ("Ricochets : {0} · max : {1}", "Skips: {0} · max: {1}") },
            // The credits (plan 17): the scans' CC BY asks for author, licence, address and a note of the change; the sounds are public domain, named as a courtesy (authors of tools/audio/sources.json, in its order).
            { "credits.shapes", ("Formes des galets d’après « Lowpoly Rocks » de Loïc Norgeot (sketchfab.com/norgeotloic), CC BY 4.0 (creativecommons.org/licenses/by/4.0), modifiées", "Pebble shapes after \"Lowpoly Rocks\" by Loïc Norgeot (sketchfab.com/norgeotloic), CC BY 4.0 (creativecommons.org/licenses/by/4.0), modified") },
            { "credits.sounds", ("Sons : enregistrements du domaine public de leesparey, nicotep, Panamatom, genghisattenborough, Sonothèque ADVL (via xeno-canto XC707075), NikoletB, Nox_Sound, Dalibor, Elements-Library, itmightgetloud, bevibeldesign, jc144940, loup_sakurafu", "Sounds: public-domain recordings by leesparey, nicotep, Panamatom, genghisattenborough, Sonothèque ADVL (via xeno-canto XC707075), NikoletB, Nox_Sound, Dalibor, Elements-Library, itmightgetloud, bevibeldesign, jc144940, loup_sakurafu") },
            { "credits.font", ("Police : Josefin Sans de Santiago Orozco, © 2010 The Josefin Sans Project Authors, SIL Open Font License 1.1 · Ciel : Yale Bright Star Catalogue ; NASA/Goddard Space Flight Center Scientific Visualization Studio, Gaia DR2 : ESA/Gaia/DPAC", "Typeface: Josefin Sans by Santiago Orozco, © 2010 The Josefin Sans Project Authors, SIL Open Font License 1.1 · Sky: Yale Bright Star Catalogue; NASA/Goddard Space Flight Center Scientific Visualization Studio, Gaia DR2: ESA/Gaia/DPAC") },   // plan 18c: the notice here, the licence's text in the app (StreamingAssets/Licenses)
        };

        public static IEnumerable<string> Keys => Table.Keys;

        public static string Get(string key, string lang)
        {
            if (!Table.TryGetValue(key, out var t)) return key;
            return lang == "fr" ? t.fr : t.en;
        }
    }
}
