using System;
using System.Collections.Generic;
using System.IO;
using MemoryWeaver.Story;
using NUnit.Framework;
using UnityEngine;

namespace MemoryWeaver.Tests
{
    public class StoryRunnerTests
    {
        const string Sample = @"{""start"":""a"",
          ""state"":[{""key"":""bond"",""value"":""0""},{""key"":""lost"",""value"":""false""}],
          ""nodes"":[
            {""id"":""a"",""lines"":[{""text"":""Hello {ชื่อ}""}],
             ""choices"":[
               {""text"":""kind"",""to"":""b"",""set"":[{""key"":""bond"",""value"":""2""}]},
               {""text"":""cold"",""to"":""b""}]},
            {""id"":""b"",""lines"":[
               {""text"":""close"",""condition"":{""key"":""bond"",""op"":"">"",""value"":""0""}},
               {""text"":""distant"",""condition"":{""key"":""bond"",""op"":""=="",""value"":""0""}}],
             ""end"":true}]}";

        static StoryRunner NewRunner() => new(StoryRunner.Parse(Sample), "Nim");

        [Test]
        public void PlayerNameIsFilledIn()
        {
            var runner = NewRunner();
            Assert.That(runner.Fill(runner.Lines()[0].text), Is.EqualTo("Hello Nim"));
        }

        [TestCase(0, "close")]
        [TestCase(1, "distant")]
        public void ChoiceChangesLaterLines(int choice, string expected)
        {
            var runner = NewRunner();
            runner.Choose(runner.Choices()[choice]);
            Assert.That(runner.Lines(), Has.Count.EqualTo(1));
            Assert.That(runner.Lines()[0].text, Is.EqualTo(expected));
            Assert.That(runner.Advance(), Is.False);
        }

        [Test]
        public void RestoreReturnsToTheSavedNodeAndState()
        {
            var runner = NewRunner();
            var save = runner.Save();
            runner.Choose(runner.Choices()[0]);
            runner.Restore(save);
            Assert.That(runner.Current.id, Is.EqualTo("a"));
            Assert.That(runner.Get("bond"), Is.EqualTo("0"));
        }

        [Test]
        public void BrokenLinkIsReported() =>
            Assert.Throws<FormatException>(() => new StoryRunner(StoryRunner.Parse(Sample.Replace("\"id\":\"b\"", "\"id\":\"c\"")), "Nim"));

        /// <summary>Plays every route of the local demo story, when this machine has it.</summary>
        [Test]
        public void EveryRouteOfTheLocalStoryReachesAnEnding()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Local/story.json");
            if (!File.Exists(path)) Assert.Ignore("No local story file on this machine.");

            var script = StoryRunner.Parse(File.ReadAllText(path));
            var endings = new HashSet<string>();
            var seen = new HashSet<string>();
            var open = new Stack<StorySave>();
            var runner = new StoryRunner(script, "Nim");
            open.Push(runner.Save());
            while (open.Count > 0)
            {
                var save = open.Pop();
                if (!seen.Add(save.NodeId + "|" + string.Join(",", save.State))) continue;
                runner.Restore(save);
                if (runner.Current.end)
                {
                    endings.Add(runner.Current.id);
                    continue;
                }
                var choices = runner.Choices();
                if (runner.Current.choices.Length > 0) Assert.That(choices, Is.Not.Empty, $"Dead end at {save.NodeId}");
                if (choices.Count == 0)
                {
                    runner.Advance();
                    open.Push(runner.Save());
                }
                foreach (var choice in choices)
                {
                    runner.Restore(save);
                    runner.Choose(choice);
                    open.Push(runner.Save());
                }
            }
            Assert.That(endings, Has.Count.EqualTo(2));
        }
    }
}
