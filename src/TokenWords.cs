using System;
using System.Collections.Generic;
using System.Linq;

namespace InterfaceTweaks
{
    // Global.Init gives some words only the category "token": those whose redirect or first word
    // type is "token", and those renamed to another word. Global.UpdateDict skips that category,
    // so the dictionary never lists them. While on, this gives each such word the categories
    // Global.Init would have given it from its category_depth, ahead of "token", and files it in
    // Global.category_dict as Global.Init files words. Keeping "token" in its categories keeps the
    // game's checks for it, such as its count of translated words, as they were. Global.UpdateDict
    // then lists the words, filtered by its hideunknown argument as it filters every word.
    internal static class TokenWords
    {
        private const string Token = "token";
        // Global.Init files words under the first 10 of their categories.
        private const int FiledCategories = 10;

        // The game's objects the words were added to, so a new Global.Init is noticed.
        private static Dictionary<string, AlienInfo> appliedText;
        private static Dictionary<string, List<AlienInfo>> appliedDict;
        // Each changed word's categories and each changed category's words, as the game had them.
        private static readonly Dictionary<AlienInfo, List<string>> oldCategories = new Dictionary<AlienInfo, List<string>>();
        private static readonly Dictionary<string, List<AlienInfo>> oldFiled = new Dictionary<string, List<AlienInfo>>();

        // Adds or removes the words as the setting says, before Global.UpdateDict lists the
        // categories. The other parts of the game that read categories run after it or only
        // check for "token", so the change can wait until the dictionary is listed.
        internal static void UpdateDictPrefix()
        {
            try
            {
                if (appliedDict != null && (!ReferenceEquals(appliedDict, Global.category_dict) || !ReferenceEquals(appliedText, Global.alien_text)))
                {
                    // Global.Init ran again and built new objects without the words.
                    Forget();
                }
                if (Plugin.TokenWords.Value && appliedDict == null)
                {
                    Apply();
                }
                else if (!Plugin.TokenWords.Value && appliedDict != null)
                {
                    Restore();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Token words: {e}");
            }
        }

        private static void Forget()
        {
            appliedText = null;
            appliedDict = null;
            oldCategories.Clear();
            oldFiled.Clear();
        }

        private static void Apply()
        {
            var text = Global.alien_text;
            var dict = Global.category_dict;
            var listed = Global.category_list;
            if (text == null || dict == null || listed == null)
            {
                return;
            }
            var changed = new HashSet<string>();
            var unfiled = 0;
            foreach (var info in text.Values)
            {
                if (info?.category == null || info.category.Count == 0 || info.category[0] != Token)
                {
                    continue;
                }
                if (!DrawnAsItself(info.word))
                {
                    unfiled++;
                    continue;
                }
                var categories = Categories(info, text).Where(c => c != Token && listed.Contains(c) && dict.ContainsKey(c)).Distinct().ToList();
                if (categories.Count == 0)
                {
                    unfiled++;
                    continue;
                }
                oldCategories[info] = info.category;
                info.category = categories.Concat(info.category).ToList();
                changed.UnionWith(categories.Take(FiledCategories));
            }
            foreach (var (category, words) in File(text, changed))
            {
                oldFiled[category] = dict[category];
                dict[category] = words;
            }
            appliedText = text;
            appliedDict = dict;
            Plugin.Log.LogInfo($"Token words: listed {oldCategories.Count} in {oldFiled.Count} categories, {unfiled} left unlisted");
        }

        private static void Restore()
        {
            foreach (var pair in oldCategories)
            {
                pair.Key.category = pair.Value;
            }
            foreach (var pair in oldFiled)
            {
                appliedDict[pair.Key] = pair.Value;
            }
            Forget();
        }

        // Draw.UpdateText1 draws a category's words by joining their IDs into text, which
        // Global.StringToListString parses. It reads some IDs as numbers and draws other glyphs
        // for them, such as a digit at a place of 4 or more, which it writes as a digit, the
        // scientific glyph, and an exponent, with a value token. Those words stay unlisted.
        private static bool DrawnAsItself(string word)
        {
            var parsed = Global.StringToListString(word, modify: false);
            return parsed.Count == 1 && parsed[0] == word;
        }

        // The categories Global.Init gives a word not filed under "token": each category within
        // one step of the word's nearest, unless that category's own redirect is "token", named by
        // what it is renamed to, then the categories of its first word type.
        private static IEnumerable<string> Categories(AlienInfo info, Dictionary<string, AlienInfo> text)
        {
            var depth = info.category_depth;
            if (depth != null && depth.Count > 0)
            {
                var nearest = depth.Values.Min();
                foreach (var pair in depth)
                {
                    if (pair.Value <= nearest + 1 && text.TryGetValue(pair.Key, out var category) && category.redirect != Token)
                    {
                        yield return category.rename != pair.Key ? category.rename : pair.Key;
                    }
                }
            }
            var type = info.wordtype != null && info.wordtype.Count > 0 ? info.wordtype[0] : null;
            if (type == "changeword" || type == "linkword")
            {
                yield return type;
            }
        }

        // The words of each given category in the order Global.Init files them: the category's
        // own word first, then each word with the category first among its categories, then each
        // with it second, and so on up to the tenth, each in the word table's order.
        private static Dictionary<string, List<AlienInfo>> File(Dictionary<string, AlienInfo> text, HashSet<string> categories)
        {
            var filed = new Dictionary<string, List<AlienInfo>>();
            foreach (var category in categories)
            {
                filed[category] = new List<AlienInfo>();
            }
            foreach (var pair in text)
            {
                foreach (var category in pair.Value.category)
                {
                    if (category == pair.Key && filed.ContainsKey(category))
                    {
                        filed[category] = new List<AlienInfo> { pair.Value };
                    }
                }
            }
            for (var m = 0; m < FiledCategories; m++)
            {
                foreach (var pair in text)
                {
                    var list = pair.Value.category;
                    if (list.Count > m && list[m] != pair.Key && filed.TryGetValue(list[m], out var words))
                    {
                        words.Add(pair.Value);
                    }
                }
            }
            return filed;
        }
    }
}
