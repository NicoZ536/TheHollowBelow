using System;
using System.Collections.Generic;

namespace HollowBelow.Narrative.Core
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

    /// <summary>Interactive terminal definition (SCRIPT_FORMAT.md "Terminals").</summary>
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
                Chapter = MiniJson.GetString(obj, "chapter", string.Empty),
                Location = MiniJson.GetString(obj, "location", string.Empty),
                Header = MiniJson.GetString(obj, "header", string.Empty)
            };
            var login = MiniJson.GetObject(obj, "login");
            if (login != null)
            {
                def.Login = new TerminalLogin
                {
                    User = Require(login, "user"),
                    Password = Require(login, "password"),
                    HintDocument = MiniJson.GetString(login, "hint_doc", string.Empty)
                };
            }
            var root = MiniJson.GetList(obj, "root") ?? throw new FormatException($"Terminal '{def.Id}' has no 'root' list.");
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
            var node = new TerminalNode { Label = MiniJson.GetString(obj, "label", string.Empty) };
            switch (type)
            {
                case "folder":
                    node.Type = TerminalNodeType.Folder;
                    var children = MiniJson.GetList(obj, "children") ?? throw new FormatException($"Terminal '{terminalId}': folder '{node.Label}' needs 'children'.");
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
                    node.Once = MiniJson.GetBool(obj, "once");
                    node.Requires = MiniJson.GetString(obj, "requires", string.Empty);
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
            string value = MiniJson.GetString(obj, key);
            if (string.IsNullOrEmpty(value)) throw new FormatException($"Missing string field '{key}'.");
            return value;
        }
    }

    public sealed class SpeakerInfo
    {
        public string Id;
        public string Display;
        public string Color;
        public string Actor;
        public string RevealedDisplay;
        public string RevealFlag;

        /// <summary>Subtitle name, honouring reveal flags (e.g. "Ada?" becomes "VOX (Teo)" after CH04).</summary>
        public string DisplayName(NarrativeState state)
        {
            if (!string.IsNullOrEmpty(RevealFlag) && !string.IsNullOrEmpty(RevealedDisplay) && state != null && state.GetBool(RevealFlag))
                return RevealedDisplay;
            return Display;
        }
    }

    public static class SpeakerRegistry
    {
        public static Dictionary<string, SpeakerInfo> FromJson(string json)
        {
            var root = MiniJson.Parse(json) as Dictionary<string, object> ?? throw new FormatException("speakers.json root must be an object.");
            var list = MiniJson.GetList(root, "speakers") ?? throw new FormatException("speakers.json needs a 'speakers' list.");
            var result = new Dictionary<string, SpeakerInfo>();
            foreach (var item in list)
            {
                var obj = item as Dictionary<string, object> ?? throw new FormatException("Speaker entry must be an object.");
                var info = new SpeakerInfo
                {
                    Id = MiniJson.GetString(obj, "id"),
                    Display = MiniJson.GetString(obj, "display", string.Empty),
                    Color = MiniJson.GetString(obj, "color", "#FFFFFF"),
                    Actor = MiniJson.GetString(obj, "actor", string.Empty),
                    RevealedDisplay = MiniJson.GetString(obj, "revealedDisplay"),
                    RevealFlag = MiniJson.GetString(obj, "revealFlag")
                };
                if (string.IsNullOrEmpty(info.Id)) throw new FormatException("Speaker without id.");
                if (result.ContainsKey(info.Id)) throw new FormatException($"Duplicate speaker '{info.Id}'.");
                result[info.Id] = info;
            }
            return result;
        }
    }
}
