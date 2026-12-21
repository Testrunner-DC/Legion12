using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using TwelveLegions.Server;
using Xunit;

namespace GrandUMIServer.Tests;

public sealed class RuleRulingCapacityTests : IDisposable
{
    private const string Key = "rules.rulings";
    private const int ByteLimit = 8 * 1024 * 1024;
    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
    private readonly string root = Path.Combine(Path.GetTempPath(), $"l12-ruling-capacity-{Guid.NewGuid():N}");

    private L12PlatformStore Open(L12Catalog? catalog = null)
    {
        var path = Path.Combine(root, "platform.json");
        return catalog is null ? new(path) : new(path, catalog.PresetDecks, officialCards: catalog.Cards,
            officialCardProducts: catalog.CardProducts);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private static string Id(int i) => $"CAPACITY-{i:D5}";

    private static string Document(int count, Func<int, string>? answer = null, bool card = false)
        => JsonSerializer.Serialize(new
        {
            schemaVersion = 2,
            entries = Enumerable.Range(1, count).Select(i => new
            {
                id = Id(i), scope = card ? "card" : "general", question = $"第{i}项如何结算？",
                answer = answer?.Invoke(i) ?? "依照已声明的目标结算，原目标失效时不改选。",
                category = "发动与响应", sourceKind = "user-ruling", sourceRef = "规则问答",
                recordedAt = "2026-12-21", status = "pending",
                cardIds = card ? new[] { "S02-06S5" } : Array.Empty<string>(),
                productIds = card ? new[] { "待纠正" } : Array.Empty<string>(),
                tags = new[] { "目标" }, topics = new[] { "effects-stack" },
                sourceIds = Array.Empty<string>(), supersedes = Array.Empty<string>(),
            }),
        }, Compact);

    private static void Unchanged(L12PlatformStore store, L12ContentEntryView before)
    {
        var after = store.GetContentEntry(Key);
        Assert.Equal(before.Version, after.Version);
        Assert.Equal(before.DraftValue, after.DraftValue);
        Assert.Equal(before.PublishedValue, after.PublishedValue);
        Assert.Equal(before.PublishedVersionId, after.PublishedVersionId);
    }

    [Fact]
    public void ChineseDraftPublishesOnlySelectedCardsAndPreservesProductsAcrossReopen()
    {
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        var store = Open(catalog);
        var admin = store.Login("Admin", "L12master").Account!;
        var input = Document(1001, i => i == 999 ? "其他草稿不可见" : "触发后重新确认目标。", card: true);
        Assert.True(input.Length > 250_000);
        var saved = store.SaveContentDraft(admin, Key, input);
        var first = store.PublishRuleItem(admin, new(Key, "entries", Id(1001), ExpectedVersion: saved.Version));
        AssertPublic(store, 1);

        L12RuleItemPublishTarget[] Targets(int count) => Enumerable.Range(1, count)
            .Select(i => new L12RuleItemPublishTarget(Key, "entries", Id(i))).ToArray();
        Assert.Throws<ArgumentException>(() => store.PublishRuleItemsBatch(admin,
            new(Targets(501), RulingsVersion: first.Version)));
        Unchanged(store, first);
        var result = store.PublishRuleItemsBatch(admin, new(Targets(500), RulingsVersion: first.Version));
        Assert.Equal(500, result.PublishedCount);
        AssertPublic(store, 501);
        var reopened = Open(catalog);
        Unchanged(reopened, Assert.Single(result.Entries));
        AssertPublic(reopened, 501);
        using var draft = JsonDocument.Parse(reopened.GetContentEntry(Key).DraftValue);
        var entries = draft.RootElement.GetProperty("entries");
        Assert.Equal(1001, entries.GetArrayLength());
        Assert.Equal("pending", entries[998].GetProperty("status").GetString());

        static void AssertPublic(L12PlatformStore store, int expected)
        {
            var value = store.PublicContents([Key]).Values[Key];
            using var parsed = JsonDocument.Parse(value);
            var rows = parsed.RootElement.GetProperty("entries").EnumerateArray().ToArray();
            Assert.Equal(expected, rows.Length);
            Assert.Equal(Enumerable.Range(1, expected - 1).Append(1001).Select(Id),
                rows.Select(x => x.GetProperty("id").GetString()).Order(StringComparer.Ordinal));
            Assert.All(rows, row =>
            {
                Assert.Equal("published", row.GetProperty("status").GetString());
                Assert.Equal("触发后重新确认目标。", row.GetProperty("answer").GetString());
                Assert.Equal(new[] { "第2季|伟大试炼", "第2季|典藏版" },
                    row.GetProperty("productIds").EnumerateArray().Select(p => p.GetString()));
            });
        }
    }

    [Fact]
    public void TenThousandEntriesAreAcceptedButOneMoreAndLongAnswersAreAtomicRejections()
    {
        var store = Open();
        var admin = store.Login("Admin", "L12master").Account!;
        var saved = store.SaveContentDraft(admin, Key, Document(10_000));
        using var draft = JsonDocument.Parse(saved.DraftValue);
        Assert.Equal(10_000, draft.RootElement.GetProperty("entries").GetArrayLength());
        Assert.Throws<ArgumentException>(() => store.SaveContentDraft(admin, Key, Document(10_001)));
        Unchanged(store, saved);
        Assert.Throws<ArgumentException>(() => store.SaveContentDraft(admin, Key, Document(1, _ => new string('甲', 8001))));
        Unchanged(store, saved);
    }

    [Fact]
    public void ExactCompactUtf8BoundaryCountsChineseBytesAndIgnoresFormatting()
    {
        const int count = 1200;
        var store = Open();
        var admin = store.Login("Admin", "L12master").Account!;
        var padding = ByteLimit - Encoding.UTF8.GetByteCount(Document(count, _ => ""));
        var perRow = padding / (3 * count);
        var remainder = padding % (3 * count);
        string Answer(int index) => new string('甲', perRow + (index <= remainder / 3 ? 1 : 0))
            + (index == count ? new string('a', remainder % 3) : "");
        var exact = Document(count, Answer);
        Assert.Equal(ByteLimit, Encoding.UTF8.GetByteCount(exact));
        var saved = store.SaveContentDraft(admin, Key, "  " + exact + "\n");
        var over = Document(count, i => Answer(i) + (i == count ? "a" : ""));
        Assert.Equal(ByteLimit + 1, Encoding.UTF8.GetByteCount(over));
        Assert.Throws<ArgumentException>(() => store.PreviewContentDraftBatch(new([new(Key, over, saved.Version)])));
        Assert.Throws<ArgumentException>(() => store.SaveContentDraft(admin, Key, over));
        Unchanged(store, saved);

        // pending 替换为 published 将使草稿增长两个字节，不能只校验较小的公开投影。
        Assert.Throws<ArgumentException>(() => store.PublishRuleItem(admin,
            new(Key, "entries", Id(1), ExpectedVersion: saved.Version)));
        Unchanged(store, saved);
        Assert.Throws<ArgumentException>(() => store.PublishRuleItemsBatch(admin,
            new([new(Key, "entries", Id(1))], RulingsVersion: saved.Version)));
        Unchanged(store, saved);
        var center = store.SaveContentDraft(admin, "rules.center", """
            {"coreBlocks":[],"quickStart":[],"tournament":[],"versions":[],"terms":[
              {"id":"T1","title":"术语","body":"术语说明","sourceRef":"复核","tags":[],"status":"pending"}]}
            """);
        Assert.Throws<ArgumentException>(() => store.PublishRuleItemsBatch(admin,
            new([new("rules.center", "terms", "T1"), new(Key, "entries", Id(1))],
                RulingsVersion: saved.Version, CenterVersion: center.Version)));
        Assert.Equal(center, store.GetContentEntry("rules.center"));
        Unchanged(store, saved);
        Assert.Empty(store.ContentBatches());
    }

    [Fact]
    public void HistorySummariesOmitBodiesAndExactBatchLookupKeepsBothVersions()
    {
        var store = Open();
        var admin = store.Login("Admin", "L12master").Account!;
        var saved = store.SaveContentDraft(admin, Key, Document(3));
        var first = store.PublishRuleItem(admin, new(Key, "entries", Id(1), ExpectedVersion: saved.Version));
        var second = Assert.Single(store.PublishRuleItemsBatch(admin, new(
            [new(Key, "entries", Id(2))], RulingsVersion: first.Version)).Entries);

        var reopened = Open();
        var summary = reopened.ContentBatches(summaryOnly: true);
        Assert.Equal(2, summary.Count);
        Assert.All(summary, batch =>
        {
            var item = Assert.Single(batch.Items);
            Assert.Equal(Key, item.Key);
            Assert.Equal("", item.PreviousValue);
            Assert.Equal("", item.PublishedValue);
            Assert.False(string.IsNullOrEmpty(item.PublishedVersionId));
        });
        var latest = Assert.Single(summary, b => b.Action == "rule-item-publish-batch");
        var detail = Assert.Single(reopened.ContentBatches(batchId: latest.Id));
        var item = Assert.Single(detail.Items);
        Assert.Equal(first.PublishedValue, item.PreviousValue);
        Assert.Equal(second.PublishedValue, item.PublishedValue);
        Assert.Equal(Assert.Single(latest.Items).PublishedVersionId, item.PublishedVersionId);
        var original = Assert.Single(summary, b => b.Action == "rule-item-publish");
        var earlier = Assert.Single(reopened.ContentBatches(limit: 1, batchId: original.Id));
        Assert.Equal(first.PublishedValue, Assert.Single(earlier.Items).PublishedValue);
        Assert.Empty(reopened.ContentBatches(batchId: latest.Id + "-missing"));
    }
}
