using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace InterfaceTweaks
{
    // On the dictionary page, a button at the left end of the right menu lists in the left panel
    // every sentence the player can see that holds the word whose definition the left panel
    // shows. Left-clicking a listed line opens where it came from, in the panel the game shows
    // that in.
    //
    // The pages the player can see are found as the game shows them: from the home menu through
    // every menu line whose gate passes, with the explanation and skill graph pages the game's
    // buttons open from each such page, the welcome message, the win pages the player has
    // unlocked, and the player's notes once the note editor is unlocked. Their text comes from
    // Global.GetInfo, as the game draws it, so lines other mods add to it are included. The
    // definitions of the words the dictionary lists follow, each line led by the defined word,
    // DefinitionJoin, and an empty cell, along with each definition's radical line.
    internal static class DictionarySearch
    {
        // The button's glyph, which the game's own click handling ignores in the right menu.
        internal const string Button = "see";
        // The results' title: these glyphs, then the word.
        private const string TitlePrefix = "sentence with";
        private const string Home = "home";
        private const string Welcome = "welcome de message";
        private const string NoteEditor = "page for write";
        private const string NoteGate = "last-riddle";
        // Between the defined word and a line of its definition, as in the definition's header. An
        // empty cell follows it, so these lines differ from sentences that start with the same glyphs.
        private const string DefinitionJoin = "be";
        // The explanations Draw.GetHelp opens on quiz and message pages, before and after its
        // count of geometry quiz wins, and on the arena game's page.
        private const string MessageHelp = "message de tutorial";
        private const string QuizHelp = "riddle de tutorial";
        private const string LaterHelp = " 2";
        private const string LaterHelpChapter = "geometry riddle";
        private const int LaterHelpWins = 5;
        private const string ArenaGame = "hero de arena game";
        private const string ArenaHelp = "hero de arena de tutorial";
        // The pages whose menus have the skill graph button, and the page it opens on each.
        private static readonly Dictionary<string, string> SkillGraphs = new Dictionary<string, string>
        {
            ["1e1 de sequence"] = "1e1 de sequence de skill graph",
            ["money enlarge"] = "money enlarge de skill graph",
            ["hero de arena"] = "hero de arena de skill graph",
            [ArenaGame] = "hero de arena de skill graph",
        };
        // Draw.CurrentPageIsMessage: a page under one of these menus, at this length of the page
        // path from the home page to it, is a message page.
        private static readonly (string Menu, int Depth)[] MessageMenus =
        {
            ("plural science de book", 4), ("optional science", 4), ("message from mankind", 3),
            ("game creator de graph", 3), ("page mark ness", 3),
        };
        private const string LastQuiz = "last riddle";
        // Draw.UpdateText shows this page's text in place of the settings page's own until any of
        // these chapters' quiz wins reach their counts.
        private const string SettingsPage = "modify game";
        private const string EarlySettingsText = "modify game 0";
        private static readonly (string Chapter, int Wins)[] SettingsWins =
        {
            ("arithmetic riddle", 11), ("mechanics riddle", 5), ("electricity riddle", 3), ("thermology riddle", 2),
        };
        // Draw.Write leaves these off the end of a line when it records the line as a link.
        private static readonly string[] LinkEndings = { " . win", " . early read" };
        // Between a word and its radicals in the line the game draws above its definition, and
        // between its two radicals.
        private static readonly string[] RadicalLead = { "de", "radicial", "be" };
        private const string RadicalJoin = "and";
        // Draw.Write's section for the left panel's body.
        private const string LeftBody = "lefttext";
        // How many pushed result lists keep their links.
        private const int KeptLinks = 20;

        private static readonly string[] Breaks = { GameText.Newline, GameText.Newpage };

        // Where a result line comes from: a page the game shows on the right, reached through the
        // menus of Path from the home page, a page it shows in the left panel, a note, or a
        // word's definition.
        private sealed class Source
        {
            internal List<string> Path;
            internal string Left;
            internal string Note;
            internal string Word;
        }

        // A result line, its source, and the tokens of the line as its source draws it.
        private sealed class Result
        {
            internal List<string> Line;
            internal Source From;
            internal List<string> Drawn;
        }

        // A page the player can see, with the menus from the home page to it, or null for a page
        // the game shows in the left panel.
        private sealed class Visit
        {
            internal string Page;
            internal List<string> Path;
        }

        private static bool buttonShown;
        // A left click on the button this frame, handled after the game's Update.
        private static bool clicked;
        // A left click on a result line this frame, handled after the game's Update.
        private static Result pending;
        // Each pushed result list's left panel history entry, with each of its lines, oldest
        // first.
        private static readonly List<(string Entry, List<Result> Results)> links = new List<(string, List<Result>)>();

        // The word whose definition the left panel shows, or whose results it shows.
        private static string SelectedWord(Draw d)
        {
            var title = d.left_title;
            if (string.IsNullOrEmpty(title) || Global.alien_text == null)
            {
                return null;
            }
            title = Global.RemoveBracket(title, removeminus: false);
            if (title.StartsWith(TitlePrefix + " ", StringComparison.Ordinal))
            {
                title = title.Substring(TitlePrefix.Length + 1);
            }
            return Global.alien_text.ContainsKey(title) ? title : null;
        }

        // At the right menu's left end, while the title row has a cell for it.
        internal static void WritePrefix(Draw __instance, ref string s, string sec)
        {
            try
            {
                if (sec != GameText.RightMenu || s == null)
                {
                    return;
                }
                buttonShown = false;
                var d = __instance;
                if (!Plugin.SearchButton.Value || d == null || d.current_page != GameText.Dictionary || SelectedWord(d) == null)
                {
                    return;
                }
                var cells = s.Split(' ').Count(GameText.TakesCell) + (d.right_title ?? "").Split(' ').Count(GameText.TakesCell);
                if (cells >= GameText.RowWidth)
                {
                    return;
                }
                s = Button + " " + s;
                buttonShown = true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Dictionary search: {e}");
            }
        }

        internal static void UpdatePrefix(Draw __instance)
        {
            clicked = false;
            pending = null;
            try
            {
                if (!Input.GetMouseButtonDown(0) || __instance == null)
                {
                    return;
                }
                var ac = UnderMouse();
                if (ac == null)
                {
                    return;
                }
                if (buttonShown && __instance.current_page == GameText.Dictionary && ac.sector == GameText.RightMenu && ac.alien_txt == Button)
                {
                    clicked = true;
                    return;
                }
                pending = LinkOf(__instance, ac);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Dictionary search: {e}");
            }
        }

        // After the game's Update, while Calculator still counts the frame as a click, so a push
        // of the entry under its calculator closes it.
        internal static void UpdatePostfix(Draw __instance)
        {
            var link = pending;
            pending = null;
            if (!clicked && link == null)
            {
                return;
            }
            clicked = false;
            try
            {
                var d = __instance;
                if (d == null)
                {
                    return;
                }
                if (link != null)
                {
                    Open(d, link);
                    return;
                }
                var word = SelectedWord(d);
                if (word == null)
                {
                    return;
                }
                var seen = new HashSet<string>();
                var found = new List<(string Text, Result Result)>();
                foreach (var r in Sentences().Where(r => r.Line.Contains(word)).Concat(DefinitionLines(word)))
                {
                    var text = string.Join(" ", r.Line);
                    if (seen.Add(text))
                    {
                        found.Add((text, r));
                    }
                }
                Plugin.Log.LogInfo($"Dictionary search: {found.Count} sentence(s)");
                d.PushLeftText(TitlePrefix + " " + word, found.Count == 0 ? GameText.Gap : string.Join(" " + GameText.Newline + " ", found.Select(f => f.Text)));
                if (found.Count > 0 && d.currenttext >= 0 && d.currenttext < d.text_history.Count)
                {
                    var entry = d.text_history[d.currenttext];
                    links.RemoveAll(l => l.Entry == entry);
                    links.Add((entry, found.Select(f => f.Result).ToList()));
                    if (links.Count > KeptLinks)
                    {
                        links.RemoveAt(0);
                    }
                }
                d.UpdateText();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Dictionary search: {e}");
            }
        }

        // The glyph under the mouse, unless a label is: a click there edits the label.
        private static AlienCharacter UnderMouse()
        {
            var cam = Camera.main;
            if (cam == null || !Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit))
            {
                return null;
            }
            var ac = hit.transform.GetComponentInParent<AlienCharacter>();
            if (ac == null || hit.transform.GetComponent<TMP_InputField>() != null)
            {
                return null;
            }
            var events = EventSystem.current;
            if (events != null)
            {
                var results = new List<RaycastResult>();
                events.RaycastAll(new PointerEventData(events) { position = Input.mousePosition }, results);
                if (results.Any(r => r.gameObject.GetComponentInParent<TMP_InputField>() != null))
                {
                    return null;
                }
            }
            return ac;
        }

        // The source of the result line the glyph is in, while the left panel shows results.
        private static Result LinkOf(Draw d, AlienCharacter ac)
        {
            if (ac.sector != LeftBody || d.currenttext < 0 || d.currenttext >= d.text_history.Count)
            {
                return null;
            }
            var entry = d.text_history[d.currenttext];
            foreach (var (e, results) in links)
            {
                // Draw.Write numbers a text's lines from 0, counting each line break.
                if (e == entry)
                {
                    return ac.line >= 0 && ac.line < results.Count ? results[ac.line] : null;
                }
            }
            return null;
        }

        // Gives result lines the game's cursor for links.
        internal static void CursorPrefix(ref Color c)
        {
            try
            {
                var d = Global.manager;
                if (d == null || c != d.DefaultColor(5) || links.Count == 0 || d.currenttext < 0 || d.currenttext >= d.text_history.Count)
                {
                    return;
                }
                var entry = d.text_history[d.currenttext];
                if (!links.Any(l => ReferenceEquals(l.Entry, entry) || l.Entry == entry))
                {
                    return;
                }
                var ac = UnderMouse();
                if (ac != null && LinkOf(d, ac) != null)
                {
                    c = d.DefaultColor(0);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Dictionary search cursor: {e}");
            }
        }

        // Opens a result line's source as the game opens it, and turns to the page of its panel
        // that shows the line.
        private static void Open(Draw d, Result r)
        {
            var s = r.From;
            if (d.current_page == NoteEditor && !string.IsNullOrEmpty(d.current_notebook))
            {
                // A note is open for editing, and the game saves and closes it only on its own
                // way out of the note editor.
                return;
            }
            if (s.Word != null)
            {
                if (Global.alien_text.TryGetValue(s.Word, out var info))
                {
                    d.PushLeftText(s.Word, DefinitionText(d, info), noparse: true);
                    d.UpdateText();
                    ShowLine(d, left: true, r.Drawn);
                }
                return;
            }
            if (s.Left != null)
            {
                d.PushLeftMessage(s.Left);
                ShowLine(d, left: true, r.Drawn);
                return;
            }
            GoTo(d, s.Path);
            if (s.Note == null)
            {
                ShowLine(d, left: false, r.Drawn);
            }
            if (s.Note != null && Global.savedata.notebook2.TryGetValue(s.Note, out var note))
            {
                // As the game opens a note clicked in the note editor's list.
                d.current_notebook = s.Note;
                d.notebook = Global.StringToListString(note, modify: false);
                d.notebook_pos = d.notebook.Count;
                d.notebook_history = new List<string> { Global.MergeString(d.notebook) };
                d.notebookpos_history = new List<int> { d.notebook_pos };
                d.PushLeftText(NoteEditor, Global.MergeStringWithCursor(d.notebook, d.notebook_pos));
                d.notebook_reposition = true;
                d.UpdateText();
                ShowLine(d, left: true, r.Drawn);
            }
        }

        // Turns the panel to the first of its pages that draws the line, or back to its first
        // page if none does. A drawn line matches when it has the same glyphs, leaving out empty
        // cells and answer slots.
        private static void ShowLine(Draw d, bool left, List<string> line)
        {
            // A panel draws a number's tokens as written or as Global.StringToListString parses
            // them, so a line matches either.
            var raw = Glyphs(line);
            var parsed = Glyphs(Global.StringToListString(string.Join(" ", line)));
            if (raw.Count == 0)
            {
                return;
            }
            // Draw.UpdateText only asks for a redraw on the next frame, and the page count and
            // the drawn glyphs come from the redraw, so each page is drawn here at once. Its tag
            // makes Draw.UpdateText1 redraw the left panel too. The game's own redraw still
            // follows and finishes the layout.
            SetPage(d, left, 0);
            d.UpdateText();
            d.UpdateText1();
            var last = left ? d.leftpagenum : d.rightpagenum;
            // A line the panel draws with the same glyphs, or failing that, the one sharing the
            // most glyphs with it, since some numbers are drawn with glyphs of their own.
            var best = 0;
            var bestPage = 0;
            for (var page = 0; page <= last; page++)
            {
                if (page > 0)
                {
                    SetPage(d, left, page);
                    d.UpdateText();
                    d.UpdateText1();
                }
                var lines = DrawnLines(d, left ? LeftBody : GameText.Body).ToList();
                if (lines.Any(l => Same(l, raw) || Same(l, parsed)))
                {
                    bestPage = page;
                    best = int.MaxValue;
                    break;
                }
                var score = lines.Select(l => Math.Max(Shared(l, raw), Shared(l, parsed))).DefaultIfEmpty(0).Max();
                if (score > best)
                {
                    best = score;
                    bestPage = page;
                }
            }
            SetPage(d, left, bestPage);
            d.UpdateText();
        }

        // How many glyphs two sorted lists of glyphs share, counting repeats.
        private static int Shared(List<string> a, List<string> b)
        {
            int i = 0, j = 0, n = 0;
            while (i < a.Count && j < b.Count)
            {
                var c = string.CompareOrdinal(a[i], b[j]);
                if (c == 0)
                {
                    n++;
                    i++;
                    j++;
                }
                else if (c < 0)
                {
                    i++;
                }
                else
                {
                    j++;
                }
            }
            return n;
        }

        private static void SetPage(Draw d, bool left, int page)
        {
            if (!left)
            {
                d.currentrightpage = page;
            }
            else if (d.currentleftpage != null && d.currenttext >= 0 && d.currenttext < d.currentleftpage.Count)
            {
                d.currentleftpage[d.currenttext] = page;
            }
        }

        private static List<string> Glyphs(IEnumerable<string> tokens) =>
            tokens.Where(t => GameText.TakesCell(t) && t != GameText.Gap && t[0] != '?').OrderBy(t => t, StringComparer.Ordinal).ToList();

        private static bool Same(List<string> a, List<string> b) => a.SequenceEqual(b);

        // The glyphs of each line the section draws, sorted, by the line's number.
        private static IEnumerable<List<string>> DrawnLines(Draw d, string sector)
        {
            var cells = d.alien_slots;
            var lines = new Dictionary<int, List<string>>();
            for (var x = 0; x < cells.GetLength(0); x++)
            {
                for (var y = 0; y < cells.GetLength(1); y++)
                {
                    var c = cells[x, y];
                    if (c == null || !c.gameObject.activeInHierarchy || c.sector != sector || string.IsNullOrEmpty(c.alien_txt) || (d.slots != null && d.slots.Contains(c)))
                    {
                        continue;
                    }
                    if (!lines.TryGetValue(c.line, out var list))
                    {
                        lines[c.line] = list = new List<string>();
                    }
                    list.Add(c.alien_txt);
                }
            }
            return lines.Values.Select(Glyphs);
        }

        // Shows the page as the player reaches it from the home page, through each menu of the
        // path in turn, so the page stack and the game's checks of it are as they would be.
        private static void GoTo(Draw d, List<string> path)
        {
            if (d.parent_page.Count > 1)
            {
                d.parent_page.RemoveRange(1, d.parent_page.Count - 1);
                d.parent_index.RemoveRange(1, d.parent_index.Count - 1);
            }
            d.current_page = d.parent_page[0];
            d.currentrightpage = d.parent_index[0];
            d.current_category = -1;
            if (path.Count == 0)
            {
                d.UpdateText();
                return;
            }
            foreach (var page in path)
            {
                d.ToPage(page);
            }
        }

        // The text Draw.Update pushes to the left panel when a word is clicked in the dictionary:
        // its word type, its radicals, and its definition.
        private static string DefinitionText(Draw d, AlienInfo info)
        {
            var w = info.word;
            var token = info.wordtype.Count > 0 && info.wordtype[0] == "token";
            var text = token ? w + " benot word newline " : w + " be " + string.Concat(info.wordtype.Select(t => t + " ")) + "newline ";
            var parts = Radicals(info);
            if (parts.Count == 2)
            {
                text += w + " de radicial be " + parts[0] + " and " + parts[1] + " newline ";
            }
            else if (parts.Count == 1)
            {
                text += w + " de radicial be " + parts[0] + " newline ";
            }
            else if (!token)
            {
                text += w + " be basic radicial newline ";
            }
            return text + " newline " + d.MergeString(info.meaning);
        }

        // Every line of text the player can see, as the tokens to draw it with.
        private static IEnumerable<Result> Sentences()
        {
            var visits = VisiblePages();
            foreach (var visit in visits)
            {
                var from = visit.Path == null ? new Source { Left = visit.Page } : new Source { Path = visit.Path };
                foreach (var line in Lines(PageText(visit.Page), gated: true))
                {
                    yield return new Result { Line = line, From = from, Drawn = line };
                }
            }
            if (Global.savedata?.notebook2 != null && Global.GetWin(NoteGate))
            {
                var editor = visits.FirstOrDefault(v => v.Page == NoteEditor && v.Path != null)?.Path ?? new List<string> { NoteEditor };
                foreach (var note in Global.savedata.notebook2)
                {
                    var from = new Source { Path = editor, Note = note.Key };
                    foreach (var line in Lines(note.Value, gated: false))
                    {
                        yield return new Result { Line = line, From = from, Drawn = line };
                    }
                }
            }
        }

        // Each line holding the word in the definition of a word the dictionary lists, as
        // Global.UpdateDict lists them with no filter: the radical line the game draws above the
        // definition when one of its radicals is the word, as drawn, and each line of the
        // definition itself that holds it, led by the defined word. The word type line is not
        // searched. The word's own definition is left out unless SearchOwnDefinition is on.
        private static IEnumerable<Result> DefinitionLines(string word)
        {
            if (Global.category_list == null || Global.category_dict == null)
            {
                yield break;
            }
            var seen = new HashSet<string>();
            foreach (var category in Global.category_list)
            {
                if (category == "token" || !Global.category_dict.TryGetValue(category, out var infos))
                {
                    continue;
                }
                foreach (var info in infos)
                {
                    if (info?.meaning == null || !seen.Add(info.word) || (info.word == word && !Plugin.SearchOwnDefinition.Value))
                    {
                        continue;
                    }
                    var from = new Source { Word = info.word };
                    var radicals = RadicalLine(info);
                    // The radicals sit after the word and RadicalLead, and after RadicalJoin.
                    if (radicals != null && radicals.Where((_, i) => i == RadicalLead.Length + 1 || i == RadicalLead.Length + 3).Contains(word))
                    {
                        yield return new Result { Line = radicals, From = from, Drawn = radicals };
                    }
                    foreach (var line in Lines(string.Join(" ", info.meaning), gated: false).Where(l => l.Contains(word)))
                    {
                        var shown = new List<string> { info.word, DefinitionJoin, GameText.Gap };
                        shown.AddRange(line);
                        yield return new Result { Line = shown, From = from, Drawn = line };
                    }
                }
            }
        }

        // The glyphs a word's two parts are renamed to, as the game names a word's radicals: none
        // for a word drawn as a single glyph or an exponent, and none for a part not in the word
        // table.
        private static List<string> Radicals(AlienInfo info)
        {
            if (info.characterstruct == PosRelation.Single || info.characterstruct == PosRelation.Exponent || info.component == null)
            {
                return new List<string>();
            }
            return info.component.Take(2).Where(c => c != null && Global.alien_text.ContainsKey(c)).Select(c => Global.alien_text[c].rename).ToList();
        }

        // The line naming a word's radicals, as the game draws it above the word's definition when
        // the word is clicked: the word, RadicalLead, and its radicals, joined by RadicalJoin. Null
        // for a word the game draws no radicals for.
        private static List<string> RadicalLine(AlienInfo info)
        {
            var parts = Radicals(info);
            if (parts.Count == 0)
            {
                return null;
            }
            var line = new List<string> { info.word };
            line.AddRange(RadicalLead);
            line.Add(parts[0]);
            if (parts.Count == 2)
            {
                line.Add(RadicalJoin);
                line.Add(parts[1]);
            }
            return line;
        }

        // The pages in the order the player meets them, each page's help pages after it. A help
        // page is one Draw.GetHelp or the skill graph button opens from the page.
        private static List<Visit> VisiblePages()
        {
            var seen = new HashSet<string>();
            var order = new List<Visit>();
            var queue = new Queue<Visit>();
            void AddLeft(string page)
            {
                if (!string.IsNullOrEmpty(page) && !string.IsNullOrEmpty(Global.GetInfo(GameText.InfoCategory, page)) && seen.Add(page))
                {
                    order.Add(new Visit { Page = page });
                }
            }
            void AddRight(string page, List<string> path)
            {
                if (!string.IsNullOrEmpty(page) && seen.Add(page))
                {
                    var visit = new Visit { Page = page, Path = path };
                    order.Add(visit);
                    queue.Enqueue(visit);
                }
            }
            AddLeft(Welcome);
            AddRight(Home, new List<string>());
            var quizzes = false;
            var messages = false;
            while (queue.Count > 0)
            {
                var visit = queue.Dequeue();
                var page = visit.Page;
                if (IsQuiz(page))
                {
                    quizzes = true;
                }
                else if (IsMessage(page, visit.Path))
                {
                    messages = true;
                }
                else
                {
                    AddLeft(page == ArenaGame ? ArenaHelp : page + GameText.ExplanationSuffix);
                }
                if (SkillGraphs.TryGetValue(page, out var graph))
                {
                    AddLeft(graph);
                }
                if (Global.link_message == null || !Global.link_message.ContainsKey(page))
                {
                    continue;
                }
                foreach (var line in Lines(PageText(page), gated: true))
                {
                    var target = LinkName(line);
                    AddRight(target, visit.Path.Concat(new[] { target }).ToList());
                }
            }
            var later = Global.CountWin(LaterHelpChapter) >= LaterHelpWins && !Global.isDemo ? LaterHelp : "";
            if (messages)
            {
                AddLeft(MessageHelp + later);
            }
            if (quizzes)
            {
                AddLeft(QuizHelp + later);
            }
            // Win pages not listed in a menu the player can see, as the game showed them.
            foreach (var page in WinPages.Shown())
            {
                AddLeft(page);
            }
            return order;
        }

        // A menu line's link, as Draw.Write records it and Draw.ToPage opens it.
        private static string LinkName(List<string> line)
        {
            var name = string.Join(" ", line.Where(t => t[0] != '(')).Trim();
            foreach (var ending in LinkEndings)
            {
                if (name.EndsWith(ending, StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - ending.Length);
                }
            }
            return name;
        }

        // As Draw.GetHelp tells quiz pages.
        private static bool IsQuiz(string page) =>
            page.Contains("riddle") && page != "bonus arithmetic riddle" && page != LastQuiz;

        // As Draw.CurrentPageIsMessage tells message pages, from the page stack the path gives.
        private static bool IsMessage(string page, List<string> path)
        {
            if (page == LastQuiz)
            {
                return false;
            }
            var depth = path.Count + 1;
            return MessageMenus.Any(m => depth == m.Depth && path.Contains(m.Menu));
        }

        // A page's text as Draw.UpdateText gets it for the right panel.
        private static string PageText(string page)
        {
            if (page == SettingsPage && SettingsWins.All(w => Global.CountWin(w.Chapter) < w.Wins))
            {
                page = EarlySettingsText;
            }
            return Global.GetInfo(GameText.InfoCategory, Global.MergeString(Global.ReverseParse(page))) ?? "";
        }

        // The lines of the text with a glyph to draw, as tokens, leaving out lines whose gate has
        // not passed, as Draw.Write does: every line after the first whose first token is a gate.
        // Gates and button marks are left out, and answer slots become empty cells, since the
        // game adds every slot it draws to the quiz's slots.
        private static IEnumerable<List<string>> Lines(string text, bool gated)
        {
            if (string.IsNullOrEmpty(text))
            {
                yield break;
            }
            var lines = new List<List<string>> { new List<string>() };
            foreach (var token in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Breaks.Contains(token))
                {
                    lines.Add(new List<string>());
                }
                else
                {
                    lines[lines.Count - 1].Add(token);
                }
            }
            for (var index = 0; index < lines.Count; index++)
            {
                var tokens = lines[index];
                if (tokens.Count == 0)
                {
                    continue;
                }
                var first = tokens[0];
                if (gated && index > 0 && first.StartsWith("[") && first.Length >= 2 && !Global.GetWin(first.Substring(1, first.Length - 2)))
                {
                    continue;
                }
                var line = new List<string>();
                foreach (var token in tokens)
                {
                    if (token[0] == '[' || token[0] == '*' || token == GameText.Cursor)
                    {
                        continue;
                    }
                    line.Add(token[0] == '?' ? GameText.Gap : token);
                }
                if (line.Any(t => GameText.TakesCell(t) && t != GameText.Gap))
                {
                    yield return line;
                }
            }
        }
    }
}
