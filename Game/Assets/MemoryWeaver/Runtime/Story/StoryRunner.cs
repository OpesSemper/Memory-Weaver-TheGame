using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MemoryWeaver.Story
{
    /// <summary>Walks the story graph. Holds no Unity objects, so it can be tested without a scene.</summary>
    public sealed class StoryRunner
    {
        public const string PlayerNameToken = "{ชื่อ}";

        readonly Dictionary<string, StoryNode> _nodes = new();
        readonly Dictionary<string, string> _state = new();

        public StoryRunner(StoryScript script, string playerName)
        {
            PlayerName = playerName;
            foreach (var node in script.nodes)
                if (!_nodes.TryAdd(node.id, node))
                    throw new FormatException($"Story node '{node.id}' appears twice.");
            foreach (var variable in script.state) _state[variable.key] = variable.value;
            foreach (var node in script.nodes)
            {
                CheckTarget(node, node.to, node.end || node.choices.Length > 0);
                foreach (var choice in node.choices) CheckTarget(node, choice.to, false);
            }
            Current = Find(script.start);
        }

        public StoryNode Current { get; private set; }

        public static StoryScript Parse(string json) =>
            JsonUtility.FromJson<StoryScript>(json) ?? throw new FormatException("The story file is empty.");

        public string Get(string key) => _state.TryGetValue(key, out var value) ? value : "";

        public string PlayerName { get; }

        public string Fill(string text) => text?.Replace(PlayerNameToken, PlayerName) ?? "";

        public List<StoryLine> Lines()
        {
            var lines = new List<StoryLine>();
            foreach (var line in Current.lines)
                if (Holds(line.condition)) lines.Add(line);
            return lines;
        }

        public List<StoryChoice> Choices()
        {
            var choices = new List<StoryChoice>();
            foreach (var choice in Current.choices)
                if (Holds(choice.condition)) choices.Add(choice);
            return choices;
        }

        public void Choose(StoryChoice choice)
        {
            foreach (var variable in choice.set) _state[variable.key] = variable.value;
            Current = Find(choice.to);
        }

        /// <summary>Moves on from a node without choices. Returns false at an ending.</summary>
        public bool Advance()
        {
            if (Current.end) return false;
            Current = Find(Current.to);
            return true;
        }

        public StorySave Save() => new(Current.id, new Dictionary<string, string>(_state));

        public void Restore(StorySave save)
        {
            _state.Clear();
            foreach (var pair in save.State) _state[pair.Key] = pair.Value;
            Current = Find(save.NodeId);
        }

        public bool Holds(StoryCondition condition)
        {
            if (condition == null || string.IsNullOrEmpty(condition.op)) return true;
            string actual = Get(condition.key);
            return condition.op switch
            {
                "==" => actual == condition.value,
                "!=" => actual != condition.value,
                ">" => Number(actual) > Number(condition.value),
                "<" => Number(actual) < Number(condition.value),
                _ => throw new FormatException($"Unknown story condition '{condition.op}'."),
            };
        }

        static int Number(string value) => int.Parse(value, CultureInfo.InvariantCulture);

        StoryNode Find(string id) =>
            id != null && _nodes.TryGetValue(id, out var node) ? node : throw new FormatException($"Story node '{id}' does not exist.");

        void CheckTarget(StoryNode node, string target, bool optional)
        {
            if (optional && string.IsNullOrEmpty(target)) return;
            if (target == null || !_nodes.ContainsKey(target))
                throw new FormatException($"Story node '{node.id}' leads to '{target}', which does not exist.");
        }
    }

    public sealed class StorySave
    {
        public StorySave(string nodeId, Dictionary<string, string> state)
        {
            NodeId = nodeId;
            State = state;
        }

        public string NodeId { get; }
        public IReadOnlyDictionary<string, string> State { get; }
    }
}
