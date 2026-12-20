using KeyGrip.App;

namespace KeyGrip.Tests;

internal static class HelpContentTests
{
    public static void Run(TestRunner tests)
    {
        tests.Run("help center has complete, linked and offline-readable topics", () =>
        {
            var topics = HelpContent.Topics;
            TestRunner.Equal(11, topics.Count, "Topic count");
            TestRunner.Equal(topics.Count, topics.Select(topic => topic.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Unique topic IDs");
            TestRunner.Equal(topics.Count, topics.Select(topic => topic.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Unique topic titles");
            TestRunner.True(topics.All(topic => topic.Blocks.Count >= 4), "Every topic has detailed content");
            TestRunner.True(topics.All(topic => topic.Summary.Length >= 40), "Every topic has a useful summary");
            TestRunner.True(topics.All(topic => topic.RelatedTopicIds.Count >= 2), "Every topic links to related reading");
            TestRunner.True(topics.All(topic => topic.Keywords.Count >= 3), "Every topic has search keywords");

            foreach (var topic in topics)
            {
                foreach (string relatedId in topic.RelatedTopicIds)
                {
                    TestRunner.True(HelpContent.Find(relatedId) is not null, $"{topic.Id} links to unknown topic {relatedId}");
                    TestRunner.True(relatedId != topic.Id, $"{topic.Id} links to itself");
                }
            }

            TestRunner.True(HelpContent.Find("troubleshooting") is not null, "Topic lookup is case-insensitive");
            TestRunner.True(HelpContent.Find("TROUBLESHOOTING") is not null, "Uppercase topic lookup");
            TestRunner.True(HelpContent.Find("no-such-topic") is null, "Unknown topic lookup returns null");
        });

        tests.Run("help search covers titles, keywords and detailed content", () =>
        {
            TestRunner.Equal(HelpContent.Topics.Count, HelpContent.Search("").Count, "Empty query returns all topics");
            TestRunner.Equal(HelpContent.Topics.Count, HelpContent.Search("   ").Count, "Whitespace query returns all topics");
            TestRunner.True(HelpContent.Search("Keyboard bindings").Any(topic => topic.Id == "bindings"), "Title search");
            TestRunner.True(HelpContent.Search("driver").Any(topic => topic.Id == "driver"), "Keyword/content search");
            TestRunner.True(HelpContent.Search("swap").Any(topic => topic.Id == "bindings"), "Body keyword search");
            TestRunner.True(HelpContent.Search("profile backup").Any(topic => topic.Id == "profiles"), "Multi-term search");
            TestRunner.True(HelpContent.Search("F8").Any(topic => topic.Id == "virtual-pad"), "Shortcut search");
            TestRunner.True(HelpContent.Search("pause key").Any(topic => topic.Id == "virtual-pad"), "Configurable pause-key search");
            TestRunner.True(HelpContent.Search("choose your own pause key").Any(topic => topic.Id == "virtual-pad"), "Pause-key instructions search");
            TestRunner.True(HelpContent.Search("zzzz-not-a-real-topic").Count == 0, "No-match search returns empty");
        });
    }
}
