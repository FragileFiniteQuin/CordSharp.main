using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CordSharp.Core.Models
{
    public class DiscordPoll
    {
        [JsonPropertyName("question")]
        public DiscordPollMedia Question { get; set; } = new();

        [JsonPropertyName("answers")]
        public List<DiscordPollAnswer> Answers { get; set; } = new();

        [JsonPropertyName("expiry")]
        public DateTimeOffset? Expiry { get; set; }

        [JsonPropertyName("results")]
        public DiscordPollResults? Results { get; set; }

        internal object ToCreatePayload()
        {
            Validate();
            return new { question = Question, answers = Answers.Select(answer => new { poll_media = answer.PollMedia }),
                duration = Duration, allow_multiselect = AllowMultiselect, layout_type = LayoutType };
        }

        internal void Validate()
        {
            if (Question?.Text is not { Length: >= 1 and <= 300 }) throw new ArgumentException("Poll questions require 1–300 characters.");
            if (Duration is < 1 or > 768) throw new ArgumentOutOfRangeException(nameof(Duration));
            if (Answers.Count is < 2 or > 10) throw new ArgumentException("Polls require 2–10 answers.");
            foreach (var answer in Answers)
                if (answer?.PollMedia == null || answer.PollMedia.Text?.Length > 55 ||
                    (string.IsNullOrEmpty(answer.PollMedia.Text) && answer.PollMedia.Emoji == null))
                    throw new ArgumentException("A poll answer requires text or an emoji, with at most 55 characters.");
        }

        [JsonPropertyName("duration")]
        public int Duration { get; set; } = 24;

        [JsonPropertyName("allow_multiselect")]
        public bool AllowMultiselect { get; set; }
        
        [JsonPropertyName("layout_type")]
        public int LayoutType { get; set; } = 1;
    }

    public class DiscordPollMedia
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("emoji")]
        public DiscordEmoji? Emoji { get; set; }
    }

    public class DiscordPollAnswer
    {
        [JsonPropertyName("answer_id")] public int? AnswerId { get; set; }
        [JsonPropertyName("poll_media")]
        public DiscordPollMedia PollMedia { get; set; } = new();
    }

    public sealed record DiscordPollResults([property: JsonPropertyName("is_finalized")] bool IsFinalized,
        [property: JsonPropertyName("answer_counts")] IReadOnlyList<DiscordPollAnswerCount> AnswerCounts);

    public sealed record DiscordPollAnswerCount([property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("count")] int Count, [property: JsonPropertyName("me_voted")] bool MeVoted);

    public class DiscordPollBuilder
    {
        private readonly DiscordPoll _poll = new();

        public DiscordPollBuilder WithQuestion(string text)
        {
            _poll.Question.Text = text;
            return this;
        }

        public DiscordPollBuilder AddAnswer(string text, DiscordEmoji? emoji = null)
        {
            _poll.Answers.Add(new DiscordPollAnswer
            {
                PollMedia = new DiscordPollMedia
                {
                    Text = text,
                    Emoji = emoji
                }
            });
            return this;
        }

        public DiscordPollBuilder WithDuration(int hours)
        {
            _poll.Duration = hours;
            return this;
        }

        public DiscordPollBuilder WithMultiselect(bool allowMultiselect)
        {
            _poll.AllowMultiselect = allowMultiselect;
            return this;
        }

        public DiscordPoll Build() { _poll.Validate(); return _poll; }
    }
}
