using System;
using System.Collections.Generic;
using HollowBelow.Core.Serialization;

namespace HollowBelow.Story.Domain
{
    public enum TerminalNodeType
    {
        Folder,
        Document,
        Text,
        Action,
        Dialogue
    }

    /// <summary>One menu entry of a terminal. Labels and texts are bilingual.</summary>
    public sealed class TerminalNode
    {
        public TerminalNodeType Type;
        public string LabelEn = string.Empty;
        public string LabelDe = string.Empty;
        /// <summary>Document node: doc.* id (bilingual document content).</summary>
        public string DocumentId;
        /// <summary>Text node: short inline text.</summary>
        public string TextEn;
        public string TextDe;
        /// <summary>Action node: story effect applied when executed, e.g. "flag.orlik_reconstructed=true".</summary>
        public string Effect;
        /// <summary>Action node: story condition that must hold (e.g. "counter.orlik_tapes>=7"), empty = none.</summary>
        public string Requires = string.Empty;
        /// <summary>Action node: puzzle that must be solved (IPuzzleQuery, ADR-023), empty = none.</summary>
        public string RequiresPuzzle = string.Empty;
        /// <summary>Action/Dialogue node: sequence started after execution (optional for actions).</summary>
        public string SequenceId;
        public readonly List<TerminalNode> Children = new List<TerminalNode>();

        public string Label(string language) => language == LocalizationTable.German && LabelDe.Length > 0 ? LabelDe : LabelEn;

        public string Text(string language) => language == LocalizationTable.German && !string.IsNullOrEmpty(TextDe) ? TextDe : TextEn;
    }

    public sealed class TerminalLogin
    {
        public string User;
        public string Password;
        /// <summary>Document that contains the clue (validated to exist).</summary>
        public string HintDocument;
    }

    /// <summary>
    /// Interactive terminal definition (ADR-023: terminals belong to story-audio). Format: docs/systems/story.md "Terminals".
    /// Content nodes reference bilingual documents and dialogue sequences; actions apply story effects (world reacts to the
    /// resulting StoryFlagChanged) and may require a story condition or a solved puzzle.
    /// </summary>
    public sealed class TerminalDefinition
    {
        public string Id;
        public string Location;
        public string Header;
        public TerminalLogin Login;
        public readonly List<TerminalNode> Root = new List<TerminalNode>();

        public static TerminalDefinition FromJson(string json)
        {
            var obj = MiniJson.Parse(json) as Dictionary<string, object>;
            if (obj == null) throw new FormatException("Terminal JSON root must be an object.");
            var def = new TerminalDefinition
            {
                Id = Require(obj, "id"),
                Location = JsonRead.String(obj, "location", string.Empty),
                Header = JsonRead.String(obj, "header", string.Empty)
            };
            if (!HollowScriptParser.IsId(def.Id, "term")) throw new FormatException($"Terminal id '{def.Id}' must be term.<name>.");
            var login = JsonRead.Object(obj, "login");
            if (login != null)
            {
                def.Login = new TerminalLogin
                {
                    User = Require(login, "user"),
                    Password = Require(login, "password"),
                    HintDocument = JsonRead.String(login, "hint_doc", string.Empty)
                };
            }
            var root = JsonRead.List(obj, "root") ?? throw new FormatException($"Terminal '{def.Id}' has no 'root' list.");
            foreach (var item in root) def.Root.Add(ParseNode(item, def.Id));
            return def;
        }

        /// <summary>Case-insensitive user, exact password (passwords are clue-based, typos should fail).</summary>
        public bool CheckLogin(string user, string password)
        {
            if (Login == null) return true;
            return string.Equals(user?.Trim(), Login.User, StringComparison.OrdinalIgnoreCase)
                   && string.Equals(password?.Trim(), Login.Password, StringComparison.Ordinal);
        }

        public IEnumerable<TerminalNode> AllNodes()
        {
            var stack = new Stack<TerminalNode>();
            for (int i = Root.Count - 1; i >= 0; i--) stack.Push(Root[i]);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                yield return node;
                for (int i = node.Children.Count - 1; i >= 0; i--) stack.Push(node.Children[i]);
            }
        }

        private static TerminalNode ParseNode(object raw, string terminalId)
        {
            var obj = raw as Dictionary<string, object> ?? throw new FormatException($"Terminal '{terminalId}': node must be an object.");
            string type = Require(obj, "type");
            var node = new TerminalNode
            {
                LabelEn = Require(obj, "label_en"),
                LabelDe = Require(obj, "label_de")
            };
            switch (type)
            {
                case "folder":
                    node.Type = TerminalNodeType.Folder;
                    var children = JsonRead.List(obj, "children") ?? throw new FormatException($"Terminal '{terminalId}': folder '{node.LabelEn}' needs 'children'.");
                    foreach (var child in children) node.Children.Add(ParseNode(child, terminalId));
                    break;
                case "document":
                    node.Type = TerminalNodeType.Document;
                    node.DocumentId = Require(obj, "doc");
                    break;
                case "text":
                    node.Type = TerminalNodeType.Text;
                    node.TextEn = Require(obj, "text_en");
                    node.TextDe = Require(obj, "text_de");
                    break;
                case "action":
                    node.Type = TerminalNodeType.Action;
                    node.Effect = Require(obj, "effect");
                    if (!StoryState.TryParseEffect(node.Effect, out _, out _, out _)) throw new FormatException($"Terminal '{terminalId}': invalid effect '{node.Effect}'.");
                    node.Requires = JsonRead.String(obj, "requires", string.Empty);
                    if (node.Requires.Length > 0 && !StoryState.TryParseCondition(node.Requires, out _, out _, out _)) throw new FormatException($"Terminal '{terminalId}': invalid condition '{node.Requires}'.");
                    node.RequiresPuzzle = JsonRead.String(obj, "requires_puzzle", string.Empty);
                    node.SequenceId = JsonRead.String(obj, "sequence");
                    break;
                case "dialogue":
                    node.Type = TerminalNodeType.Dialogue;
                    node.SequenceId = Require(obj, "sequence");
                    break;
                default:
                    throw new FormatException($"Terminal '{terminalId}': unknown node type '{type}'.");
            }
            return node;
        }

        private static string Require(Dictionary<string, object> obj, string key)
        {
            string value = JsonRead.String(obj, key);
            if (string.IsNullOrEmpty(value)) throw new FormatException($"Missing string field '{key}'.");
            return value;
        }
    }

    /// <summary>Typed accessors over Core MiniJson results.</summary>
    internal static class JsonRead
    {
        public static string String(Dictionary<string, object> obj, string key, string fallback = null) =>
            obj != null && obj.TryGetValue(key, out var v) && v is string s ? s : fallback;

        public static List<object> List(Dictionary<string, object> obj, string key) =>
            obj != null && obj.TryGetValue(key, out var v) ? v as List<object> : null;

        public static Dictionary<string, object> Object(Dictionary<string, object> obj, string key) =>
            obj != null && obj.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
    }
}
