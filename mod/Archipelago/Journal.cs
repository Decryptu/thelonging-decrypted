using System.Collections.Generic;
using System.Text;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.MessageLog.Parts;

namespace TheLongingDecrypted.Archipelago
{
    internal enum JournalKind
    {
        /// <summary>Somebody spoke, or the server answered.</summary>
        Talk,

        /// <summary>An item changed hands.</summary>
        Item,

        /// <summary>Players coming and going.</summary>
        Traffic,
    }

    internal sealed class JournalEntry
    {
        public JournalKind Kind;

        /// <summary>Concerns this slot, or was said to everybody.</summary>
        public bool Mine;

        /// <summary>Rich text for the interface.</summary>
        public string Text;
    }

    /// <summary>Everything heard from the other worlds, newest last. Only touched on the main thread.</summary>
    internal sealed class Journal
    {
        private const int Capacity = 300;
        private readonly List<JournalEntry> _entries = new List<JournalEntry>();

        /// <summary>Changes with every new line, so the interface only redraws when it has to.</summary>
        public int Version { get; private set; }

        /// <summary>Lines spoken by others since the voices were last looked at.</summary>
        public int Unread { get; private set; }

        public IReadOnlyList<JournalEntry> Entries => _entries;

        public void Add(JournalKind kind, bool mine, string text, bool unread = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (_entries.Count >= Capacity)
            {
                _entries.RemoveRange(0, 50);
            }
            _entries.Add(new JournalEntry { Kind = kind, Mine = mine, Text = text });
            Version++;
            if (unread)
            {
                Unread++;
            }
        }

        public void MarkRead() => Unread = 0;

        public void Clear()
        {
            _entries.Clear();
            Unread = 0;
            Version++;
        }

        // ---- wording ------------------------------------------------------------------------------------------------

        public const string MyColor = "#F3E08A";
        public const string PlayerColor = "#E2A98C";
        public const string PlaceColor = "#A9BD88";
        public const string QuietColor = "#9B7868";

        public static string ItemColor(ItemFlags flags)
        {
            if ((flags & ItemFlags.Advancement) != 0)
            {
                return "#E5B14F";
            }
            if ((flags & ItemFlags.Trap) != 0)
            {
                return "#DB6E5C";
            }
            return (flags & ItemFlags.NeverExclude) != 0 ? "#9DBBD8" : "#CDB3A4";
        }

        /// <summary>Colors a piece of text. Names chosen by players cannot smuggle in tags of their own.</summary>
        public static string Paint(string text, string color) => $"<color={color}>{Plain(text)}</color>";

        // The game's font draws square brackets as nothing.
        public static string Plain(string text) =>
            text?.Replace('<', '\u2039').Replace('>', '\u203A').Replace('[', '(').Replace(']', ')') ?? string.Empty;

        /// <summary>The server's own sentence, with players, items, and places colored.</summary>
        public static string Describe(LogMessage message)
        {
            var line = new StringBuilder();
            foreach (var part in message.Parts)
            {
                switch (part)
                {
                    case PlayerMessagePart player:
                        line.Append(Paint(player.Text, player.IsActivePlayer ? MyColor : PlayerColor));
                        break;
                    case ItemMessagePart item:
                        line.Append(Paint(item.Text, ItemColor(item.Flags)));
                        break;
                    case LocationMessagePart place:
                        line.Append(Paint(place.Text, PlaceColor));
                        break;
                    default:
                        line.Append(Plain(part.Text));
                        break;
                }
            }
            return line.ToString();
        }
    }
}
