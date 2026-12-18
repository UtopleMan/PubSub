namespace PubSub.InMemory;

/// <summary>
/// A binding key matched as a RabbitMQ topic exchange matches it: keys are dot-separated words, a <c>*</c> word
/// matches exactly one word, a <c>#</c> word matches zero or more, and any other word, even one holding
/// <c>*</c> or <c>#</c>, must equal its counterpart.
/// </summary>
internal sealed class TopicBinding(string bindingKey)
{
    private const string ONE_WORD = "*";
    private const string ANY_WORDS = "#";

    private readonly string[] pattern = Words(bindingKey);

    public bool Matches(string routingKey)
    {
        string[] words = Words(routingKey);
        int p = 0;
        int w = 0;
        int lastHash = -1;
        int resumeAt = 0;
        while (w < words.Length)
        {
            if (p < pattern.Length && pattern[p] == ANY_WORDS)
            {
                lastHash = p++;
                resumeAt = w;
            }
            else if (p < pattern.Length && (pattern[p] == ONE_WORD || pattern[p] == words[w]))
            {
                p++;
                w++;
            }
            else if (lastHash >= 0)
            {
                p = lastHash + 1;
                w = ++resumeAt;
            }
            else
            {
                return false;
            }
        }
        while (p < pattern.Length && pattern[p] == ANY_WORDS)
        {
            p++;
        }
        return p == pattern.Length;
    }

    // RabbitMQ reads an empty key as no words, not one empty word, so "#" matches it and "*" does not.
    private static string[] Words(string key) => key.Length == 0 ? [] : key.Split('.');
}
