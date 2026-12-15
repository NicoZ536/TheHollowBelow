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

    public sealed class TerminalNode
    {
        public TerminalNodeType Type;
        public string Label = string.Empty;
        public string DocumentId;
        public string Text;
        public string EventName;
        public bool Once;
        public string Requires = string.Empty;
        public string SequenceId;
        public readonly List<TerminalNode> Children = new List<TerminalNode>();
    }

    public sealed class TerminalLogin
    {
        public string User;
        public string Password;
        public string HintDocument;
    }

    /// <summary>
    /// Interactive terminal definition (ADR-023: terminals belong to story-audio). Content nodes reference bilingual documents
    /// (doc.*) and dialogue sequences (seq.*); actions set story flags or run sequences. Format: docs/systems/story.md "Terminals".
    /// </summary>
    public sealed class TerminalDefinition
    {
        public string Id;
        public string Chapter;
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
                Chapter = JsonRead.String(obj, "chapter", string.Empty),
                Location = JsonRead.String(obj, "location", string.Empty),
                Header = JsonRead.String(obj, "header", string.Empty)
            };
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
            var node = new TerminalNode { Label = JsonRead.String(obj, "label", string.Empty) };
            switch (type)
            {
                case "folder":
                    node.Type = TerminalNodeType.Folder;
                    var children = JsonRead.List(obj, "children") ?? throw new FormatException($"Terminal '{terminalId}': folder '{node.Label}' needs 'children'.");
                    foreach (var child in children) node.Children.Add(ParseNode(child, terminalId));
                    break;
                case "document":
                    node.Type = TerminalNodeType.Document;
                    node.DocumentId = Require(obj, "doc");
                    break;
                case "text":
                    node.Type = TerminalNodeType.Text;
                    node.Text = Require(obj, "text");
                    break;
                case "action":
                    node.Type = TerminalNodeType.Action;
                    node.EventName = Require(obj, "event");
                    node.Once = JsonRead.Bool(obj, "once");
                    node.Requires = JsonRead.String(obj, "requires", string.Empty);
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

        public static bool Bool(Dictionary<string, object> obj, string key, bool fallback = false) =>
            obj != null && obj.TryGetValue(key, out var v) && v is bool b ? b : fallback;

        public static List<object> List(Dictionary<string, object> obj, string key) =>
            obj != null && obj.TryGetValue(key, out var v) ? v as List<object> : null;

        public static Dictionary<string, object> Object(Dictionary<string, object> obj, string key) =>
            obj != null && obj.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
    }
}
