using System;

namespace MemoryWeaver.Story
{
    // Shape of the story JSON file. The file itself is local data, not part of the repository.

    [Serializable]
    public sealed class StoryScript
    {
        public string title;
        public string start;
        public StoryVariable[] state = Array.Empty<StoryVariable>();
        public StoryVariable[] labels = Array.Empty<StoryVariable>();
        public StoryNode[] nodes = Array.Empty<StoryNode>();
    }

    [Serializable]
    public sealed class StoryVariable
    {
        public string key;
        public string value;
    }

    [Serializable]
    public sealed class StoryCondition
    {
        public string key;
        /// <summary>One of ==, !=, &gt;, &lt;. Empty means there is no condition.</summary>
        public string op;
        public string value;
    }

    [Serializable]
    public sealed class StoryNode
    {
        public string id;
        public string place;
        public string name;
        public StoryLine[] lines = Array.Empty<StoryLine>();
        public StoryChoice[] choices = Array.Empty<StoryChoice>();
        public string to;
        public bool end;
        /// <summary>Character creator categories to offer after the lines.</summary>
        public string[] open = Array.Empty<string>();
    }

    /// <summary>Either a spoken line, or a cue that the game performs.</summary>
    [Serializable]
    public sealed class StoryLine
    {
        public string who;
        public string text;
        public string cue;
        public StoryCondition condition;
    }

    [Serializable]
    public sealed class StoryChoice
    {
        public string text;
        /// <summary>What the choice costs. Shown before the player confirms.</summary>
        public string price;
        public string to;
        public StoryCondition condition;
        public StoryVariable[] set = Array.Empty<StoryVariable>();
    }
}
