using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TwelveLegions.Server;

public sealed record L12SiteMediaPolicyView(string Kind, string Label, int DesktopWidth, int DesktopHeight,
    int MobileWidth, int MobileHeight, int ThumbnailWidth, int ThumbnailHeight, string SafeArea,
    IReadOnlyList<string> AcceptedOriginalFormats, bool FlexibleDimensions = false);
public sealed record L12RuleItemPublishRequest(string Key, string Collection, string ItemId,
    string? IdempotencyKey = null, long? ExpectedVersion = null, bool DryRun = false, string? Reason = null);
public sealed record L12RuleItemCreateRequest(string Key, string Collection,
    string? IdempotencyKey = null, long? ExpectedVersion = null, bool DryRun = false, string? Reason = null);
public sealed record L12RuleItemDeleteRequest(string Key, string Collection, string ItemId,
    string? IdempotencyKey = null, long? ExpectedVersion = null, bool DryRun = false, string? Reason = null);
public sealed record L12PublicContentBatchView(IReadOnlyDictionary<string, string> Values,
    DateTimeOffset ObservedAt, DateTimeOffset? NextRuleTransitionAt);

public sealed record L12SiteMediaUpload(string Kind, string OriginalFileName, string OriginalContentType,
    byte[] Original, byte[] DesktopWebp, byte[] MobileWebp, byte[] ThumbnailWebp, string AltText,
    double FocalX, double FocalY, string? DesktopAltText = null, string? MobileAltText = null,
    string? ThumbnailAltText = null, bool IndependentVariants = false);

public sealed record L12SiteMediaView(string Id, string Kind, string AltText, double FocalX, double FocalY,
    string OriginalFormat, string ContentHash, string DesktopUrl, string MobileUrl, string ThumbnailUrl,
    int DesktopWidth, int DesktopHeight, int MobileWidth, int MobileHeight, int ThumbnailWidth,
    int ThumbnailHeight, long OriginalBytes, long DeliveryBytes, string CreatedBy, DateTimeOffset CreatedAt,
    int ReferenceCount, string DesktopAltText, string MobileAltText, string ThumbnailAltText,
    bool IndependentVariants, bool IsAnimated = false);

public sealed record L12SiteMediaSearchView(IReadOnlyList<L12SiteMediaView> Items, int Page, int PageSize,
    int Total, bool HasMore);

public sealed record L12SiteMediaEmbedView(string Id, string AltText, string DesktopUrl, string MobileUrl,
    string ThumbnailUrl, int DesktopWidth, int DesktopHeight, int MobileWidth, int MobileHeight);

public sealed record L12SiteMediaFile(string Path, string ContentType, string Hash, string FileName);

public sealed record L12SiteCategoryDraft(string? Id, string Kind, string Name, string Slug, int SortOrder,
    bool Active, long? ExpectedVersion = null);

public sealed record L12SiteCategoryView(string Id, string Kind, string Name, string Slug, int SortOrder,
    bool Active, long Version, int ItemCount);

public sealed record L12SiteHomeView(string Composition, string Legal, IReadOnlyList<L12ArticleView> News,
    IReadOnlyList<L12ArticleView> Videos, IReadOnlyList<L12ArticleView> Products,
    IReadOnlyList<L12SiteMediaView> Media);
public sealed record L12SiteHomeSummaryView(string Composition, string Legal, IReadOnlyList<L12ArticleSummaryView> News,
    IReadOnlyList<L12ArticleSummaryView> Videos, IReadOnlyList<L12ArticleSummaryView> Products,
    IReadOnlyList<L12SiteMediaEmbedView> Media);

public sealed class L12SiteContentConflictException(string message) : InvalidOperationException(message);

public sealed partial class L12PlatformStore
{
    public L12ContentEntryView PublishRuleItem(L12AccountView actor, L12RuleItemPublishRequest request,
        L12AdminAuditContext? context = null)
    {
        if (!L12Authorization.HasPermission(actor, L12Permission.AdminContentPublish))
            throw new UnauthorizedAccessException("当前账号没有逐项发布规则内容的权限");
        var key = request.Key?.Trim() ?? string.Empty;
        var collection = request.Collection?.Trim() ?? string.Empty;
        var itemId = request.ItemId?.Trim() ?? string.Empty;
        if (key is not ("rules.rulings" or "rules.center")) throw new ArgumentException("只能逐项发布规则中心内容");
        var allowedCollections = key == "rules.rulings" ? new[] { "entries" }
            : new[] { "coreBlocks", "quickStart", "terms", "tournament", "versions" };
        if (!allowedCollections.Contains(collection, StringComparer.Ordinal) || string.IsNullOrWhiteSpace(itemId))
            throw new ArgumentException("规则条目标识无效");
        lock (_gate)
        {
            var row = EnsureContentEntry(key);
            if (request.ExpectedVersion.HasValue && request.ExpectedVersion.Value != row.Version)
                throw new L12ContentStateConflictException("规则草稿已被其他管理员修改，未覆盖最新内容；当前编辑已保留，可继续编辑后提交");
            var draft = JsonNode.Parse(NormalizeRuleRulingProducts(key, row.DraftValue)) as JsonObject
                ?? throw new ArgumentException("规则草稿不是有效对象");
            var draftItems = draft[collection] as JsonArray ?? throw new ArgumentException("规则草稿缺少指定分组");
            var selected = draftItems.OfType<JsonObject>().FirstOrDefault(item =>
                string.Equals(item["id"]?.GetValue<string>(), itemId, StringComparison.OrdinalIgnoreCase))
                ?? throw new KeyNotFoundException("规则草稿中找不到指定条目");
            selected["status"] = "published";

            JsonObject published;
            if (!string.IsNullOrWhiteSpace(row.PublishedValue))
                published = JsonNode.Parse(row.PublishedValue) as JsonObject ?? new JsonObject();
            else if (key == "rules.center")
            {
                published = draft.DeepClone().AsObject();
                foreach (var group in allowedCollections) published[group] = new JsonArray();
            }
            else published = new JsonObject { ["entries"] = new JsonArray() };
            var publicItems = published[collection] as JsonArray ?? new JsonArray();
            published[collection] = publicItems;
            var existingIndex = -1;
            for (var index = 0; index < publicItems.Count; index++)
                if (publicItems[index] is JsonObject current && string.Equals(current["id"]?.GetValue<string>(),
                        itemId, StringComparison.OrdinalIgnoreCase)) { existingIndex = index; break; }
            var publicItem = selected.DeepClone();
            if (existingIndex >= 0) publicItems[existingIndex] = publicItem;
            else publicItems.Add(publicItem);
            if (key == "rules.center") published[collection] = OrderPublishedRuleItems(draftItems, publicItems);

            var (nextDraft, nextPublic) = PrepareRuleItemPublication(key, draft, published);
            var previous = row.PublishedValue;
            var now = DateTimeOffset.UtcNow;
            var previousVersionId = EnsurePublishedVersion(row, actor, now);
            row.DraftValue = nextDraft;
            row.PublishedValue = nextPublic;
            var batch = new ContentBatchRow
            {
                Action = "rule-item-publish",
                SourceBatchId = $"{key}/{collection}/{itemId}",
                ActorId = actor.Id,
                ActorName = actor.Username,
                CreatedAt = now,
            };
            var version = new ContentVersionRow
            {
                BatchId = batch.Id,
                Key = key,
                Value = row.PublishedValue,
                PreviousVersionId = previousVersionId,
                Kind = "rule-item-publish",
                ActorId = actor.Id,
                ActorName = actor.Username,
                CreatedAt = now,
            };
            _data.ContentVersions.Add(version);
            batch.Items.Add(new ContentBatchItemRow
            {
                Key = key,
                PreviousValue = previous,
                PublishedValue = row.PublishedValue,
                PreviousVersionId = previousVersionId,
                PublishedVersionId = version.Id,
            });
            _data.ContentBatches.Add(batch);
            _data.Content[key] = row.PublishedValue;
            row.Status = row.DraftValue == row.PublishedValue ? "published" : "draft";
            row.UpdatedBy = actor.Username;
            row.UpdatedAt = now;
            row.PublishedBy = actor.Username;
            row.PublishedAt = now;
            row.Version++;
            row.PublishedVersionId = version.Id;
            row.RollbackVersionId = previousVersionId;
            AddAdminAudit(actor, "rule-item", "publish", $"{key}/{collection}/{itemId}", previous,
                row.PublishedValue, batch.Id, context);
            Save();
            return ToView(row);
        }
    }

    public L12ContentEntryView CreateRuleItem(L12AccountView actor, L12RuleItemCreateRequest request,
        L12AdminAuditContext? context = null)
    {
        if (!L12Authorization.HasPermission(actor, L12Permission.AdminContentDraft))
            throw new UnauthorizedAccessException("当前账号没有新建规则资料的权限");
        var key = request.Key?.Trim() ?? string.Empty;
        var collection = request.Collection?.Trim() ?? string.Empty;
        if (key != "rules.center" || !RuleCenterCollections.Contains(collection, StringComparer.Ordinal))
            throw new ArgumentException("只能在规则资料的有效分组中新建条目");
        lock (_gate)
        {
            var row = EnsureContentEntry(key);
            EnsureRuleItemVersion(row, request.ExpectedVersion);
            var draft = ParseRuleCenterDocument(row.DraftValue);
            var items = draft[collection] as JsonArray ?? new JsonArray();
            draft[collection] = items;
            var id = NextRuleCenterItemId(collection, row, draft);
            items.Add(NewRuleCenterItem(collection, id));
            var next = draft.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            ValidateSiteContentValue(key, next, false);
            row.DraftValue = next;
            row.Status = row.DraftValue == row.PublishedValue ? "published" : "draft";
            row.UpdatedBy = actor.Username;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.Version++;
            AddAdminAudit(actor, "rule-item", "create", $"{key}/{collection}/{id}", null, id,
                "稳定 ID 由系统单调分配，后续调序不会改写", context);
            Save();
            return ToView(row);
        }
    }

    public L12ContentEntryView DeleteRuleItem(L12AccountView actor, L12RuleItemDeleteRequest request,
        L12AdminAuditContext? context = null)
    {
        if (!L12Authorization.HasPermission(actor, L12Permission.AdminContentDraft))
            throw new UnauthorizedAccessException("当前账号没有删除规则资料的权限");
        var key = request.Key?.Trim() ?? string.Empty;
        var collection = request.Collection?.Trim() ?? string.Empty;
        var itemId = request.ItemId?.Trim() ?? string.Empty;
        if (key != "rules.center" || !RuleCenterCollections.Contains(collection, StringComparer.Ordinal) ||
            string.IsNullOrWhiteSpace(itemId))
            throw new ArgumentException("规则资料删除目标无效");
        lock (_gate)
        {
            var row = EnsureContentEntry(key);
            EnsureRuleItemVersion(row, request.ExpectedVersion);
            var draft = ParseRuleCenterDocument(row.DraftValue);
            var draftItems = draft[collection] as JsonArray ?? throw new ArgumentException("规则草稿缺少指定分组");
            var draftIndex = RuleItemIndex(draftItems, itemId);
            if (draftIndex < 0) throw new KeyNotFoundException("规则草稿中找不到指定条目");

            var published = ParseRuleCenterDocument(row.PublishedValue);
            var publicItems = published[collection] as JsonArray ?? new JsonArray();
            published[collection] = publicItems;
            var publicIndex = RuleItemIndex(publicItems, itemId);
            if (publicIndex >= 0 && !L12Authorization.HasPermission(actor, L12Permission.AdminContentPublish))
                throw new UnauthorizedAccessException("删除已发布规则资料需要发布权限");

            var removedDraft = draftItems[draftIndex]?.DeepClone();
            draftItems.RemoveAt(draftIndex);
            var nextDraft = draft.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            ValidateSiteContentValue(key, nextDraft, false);
            var previousPublished = row.PublishedValue;
            row.DraftValue = nextDraft;
            var now = DateTimeOffset.UtcNow;
            if (publicIndex >= 0)
            {
                publicItems.RemoveAt(publicIndex);
                var previousVersionId = EnsurePublishedVersion(row, actor, now);
                row.PublishedValue = PreparePublicContentValue(key,
                    published.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                ValidateSiteContentValue(key, row.PublishedValue, true);
                var batch = new ContentBatchRow
                {
                    Action = "rule-item-delete", SourceBatchId = $"{key}/{collection}/{itemId}",
                    ActorId = actor.Id, ActorName = actor.Username, CreatedAt = now,
                };
                var version = new ContentVersionRow
                {
                    BatchId = batch.Id, Key = key, Value = row.PublishedValue, PreviousVersionId = previousVersionId,
                    Kind = "rule-item-delete", ActorId = actor.Id, ActorName = actor.Username, CreatedAt = now,
                };
                _data.ContentVersions.Add(version);
                batch.Items.Add(new ContentBatchItemRow
                {
                    Key = key, PreviousValue = previousPublished, PublishedValue = row.PublishedValue,
                    PreviousVersionId = previousVersionId, PublishedVersionId = version.Id,
                });
                _data.ContentBatches.Add(batch);
                _data.Content[key] = row.PublishedValue;
                row.PublishedBy = actor.Username;
                row.PublishedAt = now;
                row.PublishedVersionId = version.Id;
                row.RollbackVersionId = previousVersionId;
            }
            row.Status = row.DraftValue == row.PublishedValue ? "published" : "draft";
            row.UpdatedBy = actor.Username;
            row.UpdatedAt = now;
            row.Version++;
            var auditContext = publicIndex >= 0
                ? (context ?? new L12AdminAuditContext("store")) with
                {
                    Permission = L12Authorization.Key(L12Permission.AdminContentPublish),
                }
                : context;
            AddAdminAudit(actor, "rule-item", "delete", $"{key}/{collection}/{itemId}",
                removedDraft?.ToJsonString(), null,
                publicIndex >= 0 ? "已复验发布权限并同步从公开快照移除" : "仅删除未发布草稿", auditContext);
            Save();
            return ToView(row);
        }
    }

    private static readonly string[] RuleCenterCollections =
        ["coreBlocks", "quickStart", "terms", "tournament", "versions"];

    private static JsonObject ParseRuleCenterDocument(string value)
    {
        var root = string.IsNullOrWhiteSpace(value) ? new JsonObject() : JsonNode.Parse(value) as JsonObject
            ?? throw new ArgumentException("规则中心草稿不是有效对象");
        root["schemaVersion"] = 2;
        foreach (var collection in RuleCenterCollections)
            root[collection] ??= new JsonArray();
        return root;
    }

    private static int RuleItemIndex(JsonArray items, string itemId)
    {
        for (var index = 0; index < items.Count; index++)
            if (items[index] is JsonObject item && string.Equals(item["id"]?.GetValue<string>(), itemId,
                    StringComparison.OrdinalIgnoreCase)) return index;
        return -1;
    }

    private static JsonArray OrderPublishedRuleItems(JsonArray draftItems, JsonArray publicItems)
    {
        var remaining = publicItems.OfType<JsonObject>().ToDictionary(
            item => item["id"]?.GetValue<string>() ?? string.Empty, item => item, StringComparer.OrdinalIgnoreCase);
        var ordered = new JsonArray();
        foreach (var draftItem in draftItems.OfType<JsonObject>())
        {
            var id = draftItem["id"]?.GetValue<string>() ?? string.Empty;
            if (!remaining.Remove(id, out var published)) continue;
            ordered.Add(published.DeepClone());
        }
        foreach (var published in remaining.Values) ordered.Add(published.DeepClone());
        return ordered;
    }

    private static void EnsureRuleItemVersion(ContentRow row, long? expectedVersion)
    {
        if (expectedVersion.HasValue && expectedVersion.Value != row.Version)
            throw new L12ContentStateConflictException("规则草稿已被其他管理员修改，未覆盖最新内容；当前编辑已保留，可继续编辑后提交");
    }

    private string NextRuleCenterItemId(string collection, ContentRow row, JsonObject draft)
    {
        var prefix = collection switch
        {
            "coreBlocks" => "core-rule-", "quickStart" => "rule-quick-start-", "terms" => "rule-term-",
            "tournament" => "rule-tournament-", "versions" => "rule-version-", _ => "rule-item-",
        };
        var maximum = 0;
        void InspectId(string? id)
        {
            if (id is null || !id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;
            if (int.TryParse(id[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                maximum = Math.Max(maximum, value);
        }
        void InspectDocument(string value)
        {
            try
            {
                if (JsonNode.Parse(value) is not JsonObject root || root[collection] is not JsonArray items) return;
                foreach (var item in items.OfType<JsonObject>()) InspectId(item["id"]?.GetValue<string>());
            }
            catch (JsonException) { }
        }
        InspectDocument(draft.ToJsonString());
        InspectDocument(row.PublishedValue);
        foreach (var version in _data.ContentVersions.Where(item => item.Key == "rules.center")) InspectDocument(version.Value);
        foreach (var audit in _data.AdminAudit.Where(item => item.Category == "rule-item"))
            InspectId(audit.Target.Split('/').LastOrDefault());
        maximum = Math.Max(maximum, row.RuleItemSequences.GetValueOrDefault(collection));
        var next = checked(maximum + 1);
        row.RuleItemSequences[collection] = next;
        return $"{prefix}{next:000}";
    }

    private static JsonObject NewRuleCenterItem(string collection, string id) => collection switch
    {
        "coreBlocks" => new JsonObject { ["id"] = id, ["page"] = "", ["topic"] = "新章节", ["chapter"] = "新板块", ["text"] = "请填写规则正文", ["status"] = "pending" },
        "quickStart" => new JsonObject { ["id"] = id, ["section"] = "quick-start", ["title"] = "新入门条目", ["body"] = "请填写正文", ["sourceRef"] = "待补充来源", ["tags"] = new JsonArray(), ["status"] = "pending" },
        "terms" => new JsonObject { ["id"] = id, ["section"] = "term", ["title"] = "新术语", ["body"] = "请填写正文", ["sourceRef"] = "待补充来源", ["tags"] = new JsonArray(), ["status"] = "pending" },
        "tournament" => new JsonObject { ["id"] = id, ["section"] = "tournament", ["title"] = "新赛事规则", ["body"] = "请填写正文", ["sourceRef"] = "待补充来源", ["tags"] = new JsonArray(), ["status"] = "pending" },
        "versions" => new JsonObject { ["id"] = id, ["title"] = "新版本记录", ["kind"] = "rulebook", ["sourceRef"] = "待补充来源", ["status"] = "pending", ["summary"] = "请填写版本摘要" },
        _ => throw new ArgumentException("规则资料分组无效"),
    };

    public L12PublicContentBatchView PublicContents(IEnumerable<string> keys, DateTimeOffset? observedAt = null)
    {
        lock (_gate)
        {
            var observed = observedAt ?? DateTimeOffset.UtcNow;
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in keys.Where(IsContentKeyAllowed).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var stored = _data.ContentEntries.FirstOrDefault(row => string.Equals(row.Key, key,
                    StringComparison.OrdinalIgnoreCase))?.PublishedValue ?? _data.Content.GetValueOrDefault(key, string.Empty);
                values[key] = ProjectEffectiveRuleContent(key, stored, observed);
            }
            if (values.TryGetValue("rules.center", out var center)) values["rules.center"] = HydrateRuleCenterMedia(center);
            return new L12PublicContentBatchView(values, observed, NextRuleContentTransitionLocked(observed));
        }
    }

    public DateTimeOffset? NextRuleContentTransition(DateTimeOffset? observedAt = null)
    {
        lock (_gate) return NextRuleContentTransitionLocked(observedAt ?? DateTimeOffset.UtcNow);
    }
    public const string HomeCompositionContentKey = "home.composition";
    public const string SiteLegalContentKey = "site.footer";
    public const int SiteMediaOriginalMaxBytes = 16 * 1024 * 1024;
    public const int SiteMediaDesktopMaxBytes = 5 * 1024 * 1024;
    public const int SiteMediaMobileMaxBytes = 5 * 1024 * 1024;
    public const int SiteMediaThumbnailMaxBytes = 2 * 1024 * 1024;
    public const int SiteMediaAnimatedCardArtMaxBytes = 16 * 1024 * 1024;
    public const long SiteMediaRequestMaxBytes = 64L * 1024 * 1024;
    private const int SiteMediaMaxAnimatedFrames = 400;
    private const int SiteMediaMaxAnimatedDurationMs = 15_000;

    private sealed class SiteMediaRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kind { get; set; } = "news";
        public string AltText { get; set; } = string.Empty;
        public string DesktopAltText { get; set; } = string.Empty;
        public string MobileAltText { get; set; } = string.Empty;
        public string ThumbnailAltText { get; set; } = string.Empty;
        public bool IndependentVariants { get; set; }
        public double FocalX { get; set; } = .5;
        public double FocalY { get; set; } = .5;
        public string OriginalFileName { get; set; } = string.Empty;
        public string OriginalFormat { get; set; } = "image/webp";
        public string OriginalFile { get; set; } = string.Empty;
        public string OriginalHash { get; set; } = string.Empty;
        public string ContentHash { get; set; } = string.Empty;
        public string DesktopFile { get; set; } = string.Empty;
        public string DesktopHash { get; set; } = string.Empty;
        public string MobileFile { get; set; } = string.Empty;
        public string MobileHash { get; set; } = string.Empty;
        public string ThumbnailFile { get; set; } = string.Empty;
        public string ThumbnailHash { get; set; } = string.Empty;
        public bool IsAnimated { get; set; }
        public int DesktopWidth { get; set; }
        public int DesktopHeight { get; set; }
        public int MobileWidth { get; set; }
        public int MobileHeight { get; set; }
        public int ThumbnailWidth { get; set; }
        public int ThumbnailHeight { get; set; }
        public long OriginalBytes { get; set; }
        public long DeliveryBytes { get; set; }
        public string CreatedByAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? DeletedAt { get; set; }
        public string? DeletedByAccountId { get; set; }
    }

    private sealed class SiteCategoryRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Kind { get; set; } = "news";
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public bool Active { get; set; } = true;
        public long Version { get; set; } = 1;
    }

    private static readonly IReadOnlyDictionary<string, L12SiteMediaPolicyView> MediaPolicies =
        new Dictionary<string, L12SiteMediaPolicyView>(StringComparer.OrdinalIgnoreCase)
        {
            ["hero"] = new("hero", "首页轮播", 2460, 1440, 1080, 1440, 600, 351,
                "桌面中央 70% × 70%；移动端中央 76% × 78%，标题与人物主体不得贴边",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
            ["news"] = new("news", "资讯封面", 1600, 900, 1280, 720, 480, 270,
                "全端固定 16:9；建议原图 1600×900 或更高同等比例，标题与主体保持在中央 76% × 76%",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
            ["article"] = new("article", "资讯正文图片", 0, 0, 0, 0, 0, 0,
                "不限固定尺寸与长宽比；生成交付图时完整保留原图构图，不裁切、不拉伸",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
            ["rule"] = new("rule", "规则子板块图片", 0, 0, 0, 0, 0, 0,
                "不限固定尺寸与长宽比；完整保留规则示意图构图，并填写能说明规则信息的替代文字",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
            ["card-art"] = new("card-art", "卡牌异画", 0, 0, 0, 0, 0, 0,
                "完整保留异画原始构图；上传前确认已获得可用于游戏内展示的授权，禁止上传含主动内容的 SVG",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
            ["video"] = new("video", "视频封面", 1280, 720, 1280, 720, 480, 270,
                "全端固定 16:9；建议原图 1280×720 或更高同等比例，播放主体避开四角控件区域",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
            ["product"] = new("product", "商品图片", 1600, 1200, 1200, 900, 480, 360,
                "全端固定 4:3；建议原图 1600×1200 或更高同等比例，商品主体保持在中央 78% × 78%，包装文字不得贴边",
                ["image/jpeg", "image/png", "image/webp", "image/avif"], true),
        };

    private static readonly (string Kind, string Name, string Slug)[] DefaultSiteCategories =
    [
        ("news", "官方公告", "official"), ("news", "规则勘误", "rules"),
        ("news", "赛季更新", "season"), ("news", "赛事信息", "events"),
        ("video", "规则教学", "tutorial"), ("video", "赛事回顾", "tournament"),
        ("video", "开发日志", "development"),
        ("product", "卡牌系列", "card-series"), ("product", "预组套牌", "starter-decks"),
        ("product", "周边商品", "accessories"),
    ];

    public static IReadOnlyList<L12SiteMediaPolicyView> SiteMediaPolicies()
        => MediaPolicies.Values.OrderBy(item => item.Kind).ToArray();

    private string SiteMediaRoot => Path.Combine(Path.GetDirectoryName(_path)!, "site-media");

    private void EnsureSiteContentState()
    {
        lock (_gate)
        {
            var changed = false;
            _data.AlternateArts ??= [];
            _data.AlternateArtGrants ??= [];
            _data.AlternateArtAwardRules ??= [];
            foreach (var group in DefaultSiteCategories.GroupBy(item => item.Kind))
            {
                if (_data.SiteCategories.Any(item => item.Kind == group.Key)) continue;
                var order = 0;
                foreach (var item in group)
                    _data.SiteCategories.Add(new SiteCategoryRow
                    {
                        Kind = item.Kind, Name = item.Name, Slug = item.Slug, SortOrder = order++,
                    });
                changed = true;
            }

            foreach (var article in _data.Articles)
            {
                var normalizedArticleKind = NormalizeSiteKind(article.Kind);
                if (article.Kind != normalizedArticleKind) changed = true;
                article.Kind = normalizedArticleKind;
                var category = FindCategory(article.Kind, article.CategoryId, article.Category, true);
                if (category is not null)
                {
                    if (article.CategoryId != category.Id || article.Category != category.Name) changed = true;
                    article.CategoryId = category.Id;
                    article.Category = category.Name;
                }
                if (article.Published is { } published)
                {
                    var normalizedPublishedKind = NormalizeSiteKind(published.Kind);
                    if (published.Kind != normalizedPublishedKind) changed = true;
                    published.Kind = normalizedPublishedKind;
                    var publishedCategory = FindCategory(published.Kind, published.CategoryId,
                        published.Category, true) ?? category;
                    if (publishedCategory is not null)
                    {
                        if (published.CategoryId != publishedCategory.Id ||
                            published.Category != publishedCategory.Name) changed = true;
                        published.CategoryId = publishedCategory.Id;
                        published.Category = publishedCategory.Name;
                    }
                }
                foreach (var revision in article.Revisions)
                {
                    var normalizedRevisionKind = NormalizeSiteKind(revision.Kind);
                    if (revision.Kind != normalizedRevisionKind) changed = true;
                    revision.Kind = normalizedRevisionKind;
                    var revisionCategory = FindCategory(revision.Kind, revision.CategoryId,
                        revision.Category, true) ?? category;
                    if (revisionCategory is not null)
                    {
                        if (revision.CategoryId != revisionCategory.Id ||
                            revision.Category != revisionCategory.Name) changed = true;
                        revision.CategoryId = revisionCategory.Id;
                        revision.Category = revisionCategory.Name;
                    }
                }
            }
            if (changed) Save();
        }
    }

    public IReadOnlyList<L12SiteCategoryView> PublicSiteCategories(string? kind = null)
    {
        lock (_gate)
        {
            var normalizedKind = string.IsNullOrWhiteSpace(kind) ? null : NormalizeSiteKind(kind);
            return _data.SiteCategories.Where(row => row.Active && (normalizedKind is null || row.Kind == normalizedKind))
                .OrderBy(row => row.Kind).ThenBy(row => row.SortOrder).ThenBy(row => row.Name)
                .Select(ToSiteCategoryView).ToArray();
        }
    }

    public IReadOnlyList<L12SiteCategoryView> AdminSiteCategories(string? kind = null)
    {
        lock (_gate)
        {
            var normalizedKind = string.IsNullOrWhiteSpace(kind) ? null : NormalizeSiteKind(kind);
            return _data.SiteCategories.Where(row => normalizedKind is null || row.Kind == normalizedKind)
                .OrderBy(row => row.Kind).ThenBy(row => row.SortOrder).ThenBy(row => row.Name)
                .Select(ToSiteCategoryView).ToArray();
        }
    }

    public L12SiteCategoryView SaveSiteCategory(L12AccountView actor, L12SiteCategoryDraft draft,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var kind = RequireSiteKind(draft.Kind);
            var name = LimitSiteText(draft.Name, 40);
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("分类名称不能为空");
            var slug = NormalizeSiteSlug(draft.Slug, name);
            var row = string.IsNullOrWhiteSpace(draft.Id)
                ? null : _data.SiteCategories.FirstOrDefault(item => item.Id == draft.Id.Trim());
            if (row is not null && row.Kind != kind) throw new ArgumentException("分类所属内容类型不能修改");
            if (row is not null && draft.ExpectedVersion is not null && row.Version != draft.ExpectedVersion)
            throw new L12SiteContentConflictException("分类已被其他操作更新，未覆盖最新内容；当前编辑已保留，可继续编辑后提交");
            if (_data.SiteCategories.Any(item => item.Id != row?.Id && item.Kind == kind &&
                (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(item.Slug, slug, StringComparison.OrdinalIgnoreCase))))
                throw new ArgumentException("同一内容类型下的分类名称或标识不能重复");
            var previous = row is null ? null : JsonSerializer.Serialize(ToSiteCategoryView(row));
            if (row is null)
            {
                row = new SiteCategoryRow { Kind = kind };
                _data.SiteCategories.Add(row);
            }
            var previousName = row.Name;
            row.Name = name;
            row.Slug = slug;
            row.SortOrder = Math.Clamp(draft.SortOrder, 0, 10_000);
            row.Active = draft.Active;
            row.Version++;
            if (!string.Equals(previousName, row.Name, StringComparison.Ordinal))
                RefreshCategoryReferenceNames(row);
            var result = ToSiteCategoryView(row);
            AddAdminAudit(actor, "site-category", previous is null ? "create" : "update", row.Id,
                previous, JsonSerializer.Serialize(result), null, context);
            Save();
            return result;
        }
    }

    public IReadOnlyList<L12SiteCategoryView> ReorderSiteCategories(L12AccountView actor, string kind,
        IReadOnlyList<string> ids, L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var normalizedKind = RequireSiteKind(kind);
            var rows = _data.SiteCategories.Where(item => item.Kind == normalizedKind)
                .OrderBy(item => item.SortOrder).ThenBy(item => item.Name).ToArray();
            if (ids.Count != rows.Length || ids.Distinct(StringComparer.Ordinal).Count() != rows.Length ||
                rows.Any(row => !ids.Contains(row.Id, StringComparer.Ordinal)))
                throw new ArgumentException("排序必须包含该内容类型下的全部分类且不能重复");
            for (var index = 0; index < ids.Count; index++)
            {
                var row = rows.First(item => item.Id == ids[index]);
                row.SortOrder = index;
                row.Version++;
            }
            AddAdminAudit(actor, "site-category", "reorder", normalizedKind, null,
                string.Join(',', ids), null, context);
            Save();
            return rows.OrderBy(item => item.SortOrder).Select(ToSiteCategoryView).ToArray();
        }
    }

    public void DeleteSiteCategory(L12AccountView actor, string id, string? migrateToId,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var row = _data.SiteCategories.FirstOrDefault(item => item.Id == id.Trim())
                ?? throw new KeyNotFoundException("分类不存在");
            var references = SiteCategoryReferenceCount(row.Id);
            SiteCategoryRow? target = null;
            if (references > 0)
            {
                if (string.IsNullOrWhiteSpace(migrateToId))
                    throw new L12SiteContentConflictException($"分类仍被 {references} 个内容快照引用，请选择迁移目标后再删除");
                target = _data.SiteCategories.FirstOrDefault(item => item.Id == migrateToId.Trim())
                    ?? throw new KeyNotFoundException("迁移目标分类不存在");
                if (target.Id == row.Id || target.Kind != row.Kind || !target.Active)
                    throw new ArgumentException("迁移目标必须是同一内容类型下的其他启用分类");
                MigrateCategoryReferences(row, target);
            }
            _data.SiteCategories.Remove(row);
            AddAdminAudit(actor, "site-category", "delete", row.Id, row.Name,
                target is null ? null : $"{target.Id}:{target.Name}", $"references={references}", context);
            Save();
        }
    }

    public L12SiteMediaView UploadSiteMedia(L12AccountView actor, L12SiteMediaUpload upload,
        L12AdminAuditContext? context = null)
        => UploadSiteMediaCore(actor, upload, context, null);

    internal L12SiteMediaView UploadSiteMedia(L12AuthenticatedSession authenticated, string authorization,
        L12SiteMediaUpload upload, L12AdminAuditContext? context = null)
        => UploadSiteMediaCore(authenticated.Account, upload, context, () =>
        {
            // Called only while holding _gate, so authentication reads the same staged
            // session/account generation as the media mutation, rather than its read cache.
            var current = AuthenticateSession(authorization);
            if (current is null || current.SessionId != authenticated.SessionId ||
                current.Account.Id != authenticated.Account.Id)
                throw new L12SecurityPolicyException("authentication_required", "登录已失效，请重新登录");
            if (current.Account.PermissionVersion != authenticated.Account.PermissionVersion ||
                !L12Authorization.HasPermission(current.Account, L12Permission.AdminContentDraft))
                throw new L12SecurityPolicyException("permission_denied", "账号权限已更新，未覆盖最新状态；当前编辑已保留，可继续操作");
            return current.Account;
        });

    private L12SiteMediaView UploadSiteMediaCore(L12AccountView actor, L12SiteMediaUpload upload,
        L12AdminAuditContext? context, Func<L12AccountView>? authorize)
    {
        using var deployment = EnterDeploymentMutation();
        StorageFailureInjector?.Invoke("before-site-media-authorization");
        if (authorize is not null)
            lock (_gate) actor = authorize();
        var kind = NormalizeMediaKind(upload.Kind);
        var policy = MediaPolicies[kind];
        ValidateUploadBytes(upload.Original, "原图", SiteMediaOriginalMaxBytes);
        var animatedCardArt = kind == "card-art" && IsAnimatedWebp(upload.DesktopWebp);
        var deliveryDesktopMaxBytes = animatedCardArt ? SiteMediaAnimatedCardArtMaxBytes : SiteMediaDesktopMaxBytes;
        var deliveryMobileMaxBytes = animatedCardArt ? SiteMediaAnimatedCardArtMaxBytes : SiteMediaMobileMaxBytes;
        ValidateUploadBytes(upload.DesktopWebp, "桌面 WebP", deliveryDesktopMaxBytes);
        ValidateUploadBytes(upload.MobileWebp, "移动 WebP", deliveryMobileMaxBytes);
        ValidateUploadBytes(upload.ThumbnailWebp, "缩略图 WebP",
            animatedCardArt ? SiteMediaAnimatedCardArtMaxBytes : SiteMediaThumbnailMaxBytes);
        var originalFormat = DetectImageFormat(upload.Original);
        if (!policy.AcceptedOriginalFormats.Contains(originalFormat, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("原图只允许 JPEG、PNG、WebP 或 AVIF，禁止 SVG 与其他主动内容格式");
        // Display surfaces crop or contain images as needed. Upload safety is deliberately limited to
        // trusted formats and byte ceilings so an editor is never blocked by source pixel dimensions
        // or aspect ratio.
        var desktopWebp = SanitizeDeliveryWebp(upload.DesktopWebp, null, null, "桌面 WebP", kind == "card-art");
        var mobileWebp = SanitizeDeliveryWebp(upload.MobileWebp, null, null, "移动 WebP", kind == "card-art");
        var thumbnailWebp = SanitizeDeliveryWebp(upload.ThumbnailWebp, null, null, "缩略图 WebP", kind == "card-art");
        var deliveryAnimated = IsAnimatedWebp(desktopWebp);
        // A delivered card-art animation may carry a static first-frame poster as its thumbnail: the
        // list renders the poster, the detail view renders the animation. Everything else keeps the
        // "one medium" rule so a half-animated group can never be published by accident.
        var independentPoster = kind == "card-art" && upload.IndependentVariants
            && !IsAnimatedWebp(thumbnailWebp);
        if (!independentPoster &&
            (deliveryAnimated != IsAnimatedWebp(mobileWebp) || deliveryAnimated != IsAnimatedWebp(thumbnailWebp)))
            throw new ArgumentException("卡牌异画的桌面、移动和缩略版本必须统一为静态或动态图");
        // 动画卡牌异画必须自带静态首帧缩略图。此前只靠前端上传 UI 自觉生成海报，用非浏览器
        // 工具上传时缩略图会退回整段动画（单张曾达 13.8 MB，列表页直接拉满），这正是 webp
        // 卡顿的根因，只能靠事后回填补救。这里改成上传期 fail-closed。
        if (deliveryAnimated && IsAnimatedWebp(thumbnailWebp))
            throw new ArgumentException("动画卡牌异画必须同时提交静态首帧缩略图；缩略版本不能是同一段动画");
        var desktopDimensions = ReadWebpDimensions(desktopWebp);
        var mobileDimensions = ReadWebpDimensions(mobileWebp);
        var thumbnailDimensions = ReadWebpDimensions(thumbnailWebp);
        if (!double.IsFinite(upload.FocalX) || !double.IsFinite(upload.FocalY) ||
            upload.FocalX is < 0 or > 1 || upload.FocalY is < 0 or > 1)
            throw new ArgumentException("裁切焦点必须位于图片范围内");

        var altText = LimitSiteText(upload.AltText, 180);
        var desktopAltText = LimitSiteText(string.IsNullOrWhiteSpace(upload.DesktopAltText) ? altText : upload.DesktopAltText, 180);
        var mobileAltText = LimitSiteText(string.IsNullOrWhiteSpace(upload.MobileAltText) ? altText : upload.MobileAltText, 180);
        var thumbnailAltText = LimitSiteText(string.IsNullOrWhiteSpace(upload.ThumbnailAltText) ? altText : upload.ThumbnailAltText, 180);
        if (kind == "hero")
        {
            if (!upload.IndependentVariants)
                throw new ArgumentException("新轮播素材必须同时提交桌面、移动和缩略三个独立构图版本");
            if (string.IsNullOrWhiteSpace(desktopAltText) || string.IsNullOrWhiteSpace(mobileAltText) ||
                string.IsNullOrWhiteSpace(thumbnailAltText))
                throw new ArgumentException("轮播桌面、移动和缩略版本都必须填写替代文字");
        }

        var originalHash = ContentHash(upload.Original);
        var desktopHash = ContentHash(desktopWebp);
        var mobileHash = ContentHash(mobileWebp);
        var thumbnailHash = ContentHash(thumbnailWebp);
        var groupHash = ContentHash(Encoding.UTF8.GetBytes(
            $"l12-site-media-v2\n{kind}\n{originalHash}\n{desktopHash}\n{mobileHash}\n{thumbnailHash}"));
        var originalExtension = originalFormat switch
        {
            "image/jpeg" => ".jpg", "image/png" => ".png", "image/avif" => ".avif", _ => ".webp",
        };

        var prepared = PrepareImmutableMediaGroup(
            new PendingMediaFile(upload.Original, originalHash, originalExtension),
            new PendingMediaFile(desktopWebp, desktopHash, ".webp"),
            new PendingMediaFile(mobileWebp, mobileHash, ".webp"),
            new PendingMediaFile(thumbnailWebp, thumbnailHash, ".webp"));
        try
        {
        lock (_gate)
        {
            if (authorize is not null) actor = authorize();
            var stagedState = _data;
            var auditBefore = stagedState.AdminAudit.ToList();
            var row = new SiteMediaRow
            {
                Kind = kind,
                AltText = desktopAltText,
                DesktopAltText = desktopAltText,
                MobileAltText = mobileAltText,
                ThumbnailAltText = thumbnailAltText,
                IndependentVariants = (kind == "hero" && upload.IndependentVariants) || independentPoster,
                FocalX = upload.FocalX,
                FocalY = upload.FocalY,
                OriginalFileName = LimitSiteText(Path.GetFileName(upload.OriginalFileName), 180),
                OriginalFormat = originalFormat,
                OriginalFile = prepared.Files[0],
                OriginalHash = originalHash,
                ContentHash = groupHash,
                DesktopFile = prepared.Files[1],
                DesktopHash = desktopHash,
                MobileFile = prepared.Files[2],
                MobileHash = mobileHash,
                ThumbnailFile = prepared.Files[3],
                ThumbnailHash = thumbnailHash,
                IsAnimated = deliveryAnimated,
                DesktopWidth = desktopDimensions.Width,
                DesktopHeight = desktopDimensions.Height,
                MobileWidth = mobileDimensions.Width,
                MobileHeight = mobileDimensions.Height,
                ThumbnailWidth = thumbnailDimensions.Width,
                ThumbnailHeight = thumbnailDimensions.Height,
                OriginalBytes = upload.Original.LongLength,
                DeliveryBytes = desktopWebp.LongLength + mobileWebp.LongLength + thumbnailWebp.LongLength,
                CreatedByAccountId = actor.Id,
            };
            var durable = false;
            try
            {
                PublishImmutableMediaGroup(prepared);
                _data.SiteMedia.Add(row);
                AddAdminAudit(actor, "site-media", "upload", row.Id, null,
                    $"{row.Kind}:{row.ContentHash}",
                    $"desktop={desktopHash};mobile={mobileHash};thumb={thumbnailHash};independent={row.IndependentVariants}", context);
                StorageFailureInjector?.Invoke("before-site-media-save");
                Save();
                // Nested administrative imports defer Save to their outer transaction.
                durable = _adminTransactionDepth == 0;
                StorageFailureInjector?.Invoke("after-site-media-save");
                return ToSiteMediaView(row);
            }
            catch
            {
                if (!durable)
                {
                    _data.SiteMedia.Remove(row);
                    // AddAdminAudit can trim the entire audit window before Save runs.
                    // Restore that complete window only on our original staged object;
                    // Save/conflict recovery may have replaced it with another writer's facts.
                    if (ReferenceEquals(_data, stagedState)) _data.AdminAudit = auditBefore;
                }
                throw;
            }
        }
        }
        finally { DeletePreparedMediaFiles(prepared); }
    }

    public IReadOnlyList<L12SiteMediaView> AdminSiteMedia(string? kind = null, int limit = 500)
    {
        lock (_gate)
        {
            var normalizedKind = string.IsNullOrWhiteSpace(kind) ? null : NormalizeMediaKind(kind);
            var rows = _data.SiteMedia.Where(row => row.DeletedAt is null && (normalizedKind is null || row.Kind == normalizedKind))
                .OrderByDescending(row => row.CreatedAt).Take(Math.Clamp(limit, 1, 1000))
                .ToArray();
            return CreateSiteMediaViews(rows);
        }
    }

    public L12SiteMediaSearchView SearchSiteMedia(string? kind = null, string? search = null,
        int page = 1, int pageSize = 24, string? id = null, IReadOnlyList<string>? ids = null)
    {
        var query = (search ?? string.Empty).Trim();
        if (query.Length > 160) throw new ArgumentException("素材搜索不能超过160个字符");
        var exactId = string.IsNullOrWhiteSpace(id) ? null : id.Trim();
        if (exactId?.Length > 100) throw new ArgumentException("素材编号不能超过100个字符");
        if (ids is { Count: > 100 } || ids?.Any(value => string.IsNullOrWhiteSpace(value) || value.Length > 100) == true)
            throw new ArgumentException("每次最多查询100个有效素材编号");
        var exactIds = ids?.ToHashSet(StringComparer.Ordinal);
        var normalizedKind = string.IsNullOrWhiteSpace(kind) ? null : NormalizeMediaKind(kind);
        var size = Math.Clamp(pageSize, 1, 100);
        lock (_gate)
        {
            var matches = _data.SiteMedia.Where(row => row.DeletedAt is null
                && (exactId is null || string.Equals(row.Id, exactId, StringComparison.Ordinal))
                && (exactIds is null || exactIds.Contains(row.Id))
                && (normalizedKind is null || row.Kind == normalizedKind)
                && (query.Length == 0 || row.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || row.AltText.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || row.ContentHash.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();
            var selectedPage = Math.Clamp(page, 1, Math.Max(1, (int)((matches.LongLength + size - 1) / size)));
            // Only the requested page pays for reference-count/public view projection.
            var items = CreateSiteMediaViews(matches.Skip((selectedPage - 1) * size).Take(size).ToArray());
            return new(items, selectedPage, size, matches.Length, (long)selectedPage * size < matches.Length);
        }
    }

    public void DeleteSiteMedia(L12AccountView actor, string id, L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var row = ActiveMedia(id) ?? throw new KeyNotFoundException("素材不存在");
            var references = SiteMediaReferenceCount(row.Id);
            if (references > 0)
                throw new L12SiteContentConflictException($"素材仍被 {references} 个草稿、发布快照或历史版本引用，必须先解除引用");
            row.DeletedAt = DateTimeOffset.UtcNow;
            row.DeletedByAccountId = actor.Id;
            AddAdminAudit(actor, "site-media", "soft-delete", row.Id, row.OriginalHash, null,
                "内容寻址文件保留用于恢复与审计", context);
            Save();
        }
    }

    // A card-art animation is uploaded as one heavy file for all three variants, so every list that
    // renders it pays for the whole animation. Replacing only the thumbnail with a static first-frame
    // poster keeps the delivered art untouched while making lists cheap.
    public L12SiteMediaView ReplaceSiteMediaThumbnail(L12AccountView actor, string id, byte[] thumbnailWebp,
        string? thumbnailAltText, L12AdminAuditContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(thumbnailWebp);
        // The poster is a single frame by construction; an animated thumbnail would defeat the point.
        var sanitized = SanitizeDeliveryWebp(thumbnailWebp, null, null, "缩略图 WebP");
        if (IsAnimatedWebp(sanitized))
            throw new ArgumentException("缩略图必须是静态首帧海报，不能提交动画");
        var dimensions = ReadWebpDimensions(sanitized);
        var hash = ContentHash(sanitized);
        var prepared = PrepareImmutableMediaGroup(new PendingMediaFile(sanitized, hash, ".webp"));
        try
        {
            lock (_gate)
            {
                var row = ActiveMedia(id) ?? throw new KeyNotFoundException("素材不存在");
                var previousHash = row.ThumbnailHash;
                if (string.Equals(previousHash, hash, StringComparison.Ordinal))
                    return ToSiteMediaView(row);
                PublishImmutableMediaGroup(prepared);
                row.ThumbnailFile = prepared.Files[0];
                row.ThumbnailHash = hash;
                row.ThumbnailWidth = dimensions.Width;
                row.ThumbnailHeight = dimensions.Height;
                row.ThumbnailAltText = LimitSiteText(
                    string.IsNullOrWhiteSpace(thumbnailAltText) ? row.AltText : thumbnailAltText, 180);
                // From here on the variants are deliberately different; record it so a later full
                // upload path does not "repair" the poster back into the animation.
                row.IndependentVariants = true;
                AddAdminAudit(actor, "site-media", "thumbnail-replace", row.Id, previousHash, hash,
                    $"kind={row.Kind};thumb={hash}", context);
                Save();
                return ToSiteMediaView(row);
            }
        }
        catch
        {
            DeletePreparedMediaFiles(prepared);
            throw;
        }
    }

    public L12SiteMediaFile? ResolveSiteMediaFile(string id, string variant, string fileName)
    {
        lock (_gate)
        {
            var row = ActiveMedia(id);
            if (row is null) return null;
            var resolved = variant.ToLowerInvariant() switch
            {
                "desktop" => (row.DesktopFile, row.DesktopHash),
                "mobile" => (row.MobileFile, row.MobileHash),
                "thumbnail" => (row.ThumbnailFile, row.ThumbnailHash),
                _ => default,
            };
            if (string.IsNullOrWhiteSpace(resolved.Item1)) return null;
            var expectedName = $"{resolved.Item2}.webp";
            if (!string.Equals(fileName, expectedName, StringComparison.OrdinalIgnoreCase)) return null;
            var path = Path.GetFullPath(Path.Combine(SiteMediaRoot, resolved.Item1));
            var root = Path.GetFullPath(SiteMediaRoot) + Path.DirectorySeparatorChar;
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
            return new L12SiteMediaFile(path, "image/webp", resolved.Item2, expectedName);
        }
    }

    public L12SiteHomeView PublicSiteHome()
    {
        lock (_gate)
        {
            var news = PublicArticles(null, null, 7, "news");
            var videos = PublicArticles(null, null, 6, "video");
            var products = PublicArticles(null, null, 8, "product");
            var mediaIds = SiteContentMediaIds(GetContent(HomeCompositionContentKey)).ToHashSet(StringComparer.Ordinal);
            foreach (var article in news.Concat(videos).Concat(products))
                if (!string.IsNullOrWhiteSpace(article.MediaAssetId)) mediaIds.Add(article.MediaAssetId!);
            var media = _data.SiteMedia.Where(row => row.DeletedAt is null && mediaIds.Contains(row.Id))
                .Select(ToSiteMediaView).ToArray();
            return new L12SiteHomeView(GetContent(HomeCompositionContentKey, "{}"),
                GetContent(SiteLegalContentKey, "{}"), news, videos, products, media);
        }
    }

    public L12SiteHomeSummaryView PublicSiteHomeSummary()
    {
        return GetOrCreatePublicReadCache("site-home-summary", BuildPublicSiteHomeSummary);
    }

    private L12SiteHomeSummaryView BuildPublicSiteHomeSummary()
    {
        lock (_gate)
        {
            var news = PublicArticleSummaries(null, null, 7, "news");
            var videos = PublicArticleSummaries(null, null, 6, "video");
            var products = PublicArticleSummaries(null, null, 8, "product");
            var composition = GetContent(HomeCompositionContentKey, "{}");
            var mediaIds = SiteContentMediaIds(composition).ToHashSet(StringComparer.Ordinal);
            foreach (var article in news.Concat(videos).Concat(products))
                if (!string.IsNullOrWhiteSpace(article.MediaAssetId)) mediaIds.Add(article.MediaAssetId!);
            // Homepage covers need delivery metadata, not body embeds or administrative reference scans.
            var media = _data.SiteMedia.Where(row => row.DeletedAt is null && mediaIds.Contains(row.Id))
                .Select(ToSiteMediaEmbedView).ToArray();
            return new(composition, GetContent(SiteLegalContentKey, "{}"), news, videos, products, media);
        }
    }

    internal void ValidateSiteContentValue(string key, string value, bool publishing)
    {
        if (string.Equals(key, "rules.rulings", StringComparison.OrdinalIgnoreCase))
        {
            ValidateRuleRulings(value, publishing);
            return;
        }
        if (string.Equals(key, "rules.center", StringComparison.OrdinalIgnoreCase))
        {
            ValidateRuleCenter(value);
            return;
        }
        if (!string.Equals(key, HomeCompositionContentKey, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(key, SiteLegalContentKey, StringComparison.OrdinalIgnoreCase)) return;
        if (value.Length > 250_000) throw new ArgumentException("站点编排内容超过 250KB 限制");
        if (string.IsNullOrWhiteSpace(value)) return;
        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("站点编排必须是 JSON 对象");
            if (string.Equals(key, SiteLegalContentKey, StringComparison.OrdinalIgnoreCase))
            {
                ValidateJsonString(document.RootElement, "copyright", 300);
                ValidateJsonString(document.RootElement, "trademark", 1200);
                ValidateJsonString(document.RootElement, "registration", 200);
                ValidateOptionalSiteUrl(JsonString(document.RootElement, "contactHref"), "联系链接");
                return;
            }

            if (document.RootElement.TryGetProperty("heroSlides", out var slides))
            {
                if (slides.ValueKind != JsonValueKind.Array || slides.GetArrayLength() > 24)
                    throw new ArgumentException("首页轮播最多 24 张且必须是数组");
                foreach (var slide in slides.EnumerateArray())
                {
                    ValidateJsonString(slide, "id", 80);
                    ValidateHeroCopyString(slide, "eyebrow", 80);
                    ValidateHeroCopyString(slide, "title", 180);
                    ValidateHeroCopyString(slide, "summary", 600);
                    ValidateHeroCopyString(slide, "footer", 180);
                    ValidateOptionalSiteUrl(JsonString(slide, "href"), "轮播链接");
                    var enabled = !slide.TryGetProperty("enabled", out var enabledValue) || enabledValue.ValueKind != JsonValueKind.False;
                    var mediaId = JsonString(slide, "mediaAssetId");
                    if (publishing && enabled)
                    {
                        var media = ActiveMedia(mediaId);
                        if (media is null || media.Kind != "hero")
                            throw new ArgumentException("每个启用的轮播项都必须引用已上传的首页轮播素材");
                    }
                }
            }
            if (document.RootElement.TryGetProperty("notices", out var notices))
            {
                if (notices.ValueKind != JsonValueKind.Array || notices.GetArrayLength() > 50)
                    throw new ArgumentException("首页通知按钮最多 50 条且必须是数组");
                foreach (var notice in notices.EnumerateArray())
                {
                    ValidateJsonString(notice, "label", 80);
                    var href = JsonString(notice, "href");
                    ValidateOptionalSiteUrl(href, "通知按钮链接");
                    var enabled = !notice.TryGetProperty("enabled", out var enabledValue) || enabledValue.ValueKind != JsonValueKind.False;
                    if (!publishing || !enabled) continue;
                    if (!TryParseHomeNoticeArticleId(href, out var articleId))
                        throw new ArgumentException("启用的首页通知按钮必须选择一篇已发布资讯");
                    var article = _data.Articles.FirstOrDefault(row => row.Id == articleId && row.Published is not null &&
                        row.Published.Kind == "news" && row.Status == "published");
                    if (article is null) throw new ArgumentException("首页通知按钮引用的资讯不存在或尚未发布");
                }
            }
        }
        catch (JsonException error) { throw new ArgumentException($"站点编排 JSON 无效：{error.Message}"); }
    }

    private static bool TryParseHomeNoticeArticleId(string href, out string articleId)
    {
        const string canonicalPrefix = "/news/";
        const string legacyPrefix = "/news#article-";
        var prefix = href.StartsWith(canonicalPrefix, StringComparison.Ordinal) ? canonicalPrefix
            : href.StartsWith(legacyPrefix, StringComparison.Ordinal) ? legacyPrefix
            : null;
        articleId = prefix is null ? string.Empty : href[prefix.Length..];
        return articleId.Length > 0 && !articleId.Contains('/') && !articleId.Contains('\\')
            && !articleId.Contains('?') && !articleId.Contains('#');
    }

    // Measure canonical UTF-8, independent of input indentation or escaped Chinese characters.
    private static readonly JsonSerializerOptions RulingJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All),
    };

    private static string SerializeRuleDocument(string key, JsonObject document) =>
        document.ToJsonString(string.Equals(key, "rules.rulings", StringComparison.OrdinalIgnoreCase)
            ? RulingJson : new JsonSerializerOptions { WriteIndented = true });

    private (string Draft, string Published) PrepareRuleItemPublication(string key, JsonObject draft, JsonObject published)
    {
        var nextDraft = SerializeRuleDocument(key, draft);
        ValidateSiteContentValue(key, nextDraft, false);
        var nextPublic = PreparePublicContentValue(key, SerializeRuleDocument(key, published));
        ValidateSiteContentValue(key, nextPublic, true);
        return (nextDraft, nextPublic);
    }

    /// <summary>
    /// 公开裁定采用结构化草稿，而不是把原始问答表直接推到玩家页面。
    /// pending 记录可以保存在草稿中供逐条复核，但不得随发布批次公开。
    /// </summary>
    private string NormalizeRuleRulingProducts(string key, string value)
    {
        if (!string.Equals(key, "rules.rulings", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(value)) return value;
        try
        {
            var root = JsonNode.Parse(value) as JsonObject;
            if (root?["entries"] is not JsonArray entries) return value;
            if (_officialCardProducts.Count == 0) return root.ToJsonString(RulingJson);
            foreach (var entry in entries.OfType<JsonObject>())
            {
                var scope = entry["scope"]?.GetValue<string>();
                if (scope is not ("card" or "errata")) continue;
                var cardIds = entry["cardIds"] is JsonArray ids
                    ? ids.Select(node => node?.GetValue<string>()?.Trim()).Where(id => !string.IsNullOrWhiteSpace(id))
                        .Select(id => id!).Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToArray()
                    : [];
                var products = cardIds.Where(_officialCardProducts.ContainsKey)
                    .SelectMany(id => _officialCardProducts[id]).Distinct(StringComparer.Ordinal).ToArray();
                var productIds = new JsonArray();
                foreach (var product in products) productIds.Add(product);
                entry["productIds"] = productIds;
            }
            return root.ToJsonString(RulingJson);
        }
        catch (JsonException) { return value; }
        catch (InvalidOperationException) { return value; }
    }

    private static void ValidateRuleRulings(string value, bool publishing)
    {
        if (Encoding.UTF8.GetByteCount(value) > 8 * 1024 * 1024)
            throw new ArgumentException("规则裁定内容超过 8 MiB 限制");
        if (string.IsNullOrWhiteSpace(value)) return;
        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("entries", out var entries) ||
                entries.ValueKind != JsonValueKind.Array)
                throw new ArgumentException("规则裁定必须是包含 entries 数组的 JSON 对象");
            var schemaVersion = RuleContentSchemaVersion(document.RootElement);
            if (entries.GetArrayLength() > 10_000) throw new ArgumentException("规则裁定最多 10000 条");

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) throw new ArgumentException("每条规则裁定必须是 JSON 对象");
                var id = RequireRulingText(entry, "id", 100);
                if (!id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.'))
                    throw new ArgumentException("规则裁定 id 只能使用英文、数字、连字符、下划线或句点");
                if (!ids.Add(id)) throw new ArgumentException($"规则裁定 id 重复：{id}");

                RequireRulingText(entry, "question", 500);
                RequireRulingText(entry, "answer", 8000);
                RequireRulingText(entry, "category", 100);
                RequireRulingText(entry, "sourceRef", 300);
                var recordedAt = RequireRulingText(entry, "recordedAt", 40);
                if (!DateTimeOffset.TryParse(recordedAt, out _)) throw new ArgumentException("规则裁定 recordedAt 必须是有效日期");
                if (entry.TryGetProperty("effectiveAt", out var effectiveAt) && effectiveAt.ValueKind is not JsonValueKind.Null)
                {
                    var effectiveAtText = RequireRulingText(entry, "effectiveAt", 40);
                    if (!ParseRuleEffectiveAt(effectiveAtText).HasValue) throw new ArgumentException("规则裁定 effectiveAt 必须是有效日期");
                }

                RequireRulingChoice(entry, "scope", ["general", "card", "errata", "construction", "tournament"]);
                RequireRulingChoice(entry, "sourceKind", ["rulebook", "official-faq", "user-ruling", "designer-ruling"]);
                RequireRulingChoice(entry, "status", ["published", "pending", "superseded"]);

                ValidateRulingStringArray(entry, "cardIds", 64, 80);
                ValidateRulingStringArray(entry, "productIds", 64, 80);
                ValidateRulingStringArray(entry, "tags", 32, 80);
                if (schemaVersion >= 2)
                {
                    var topics = ValidateRulingStringArray(entry, "topics", 9, 40);
                    var allowedTopics = new[] { "game-setup", "turn-flow", "battle", "effects-stack",
                        "costs-resources", "zones-state", "disaster-trial", "deck-construction", "tournament" };
                    if (topics.Count == 0 || topics.Any(topic => !allowedTopics.Contains(topic, StringComparer.Ordinal)))
                        throw new ArgumentException($"规则裁定 {id} 的 topics 含无效主题");
                    if (topics.Distinct(StringComparer.Ordinal).Count() != topics.Count)
                        throw new ArgumentException($"规则裁定 {id} 的 topics 不能重复");
                }
                ValidateRulingStringArray(entry, "sourceIds", 64, 100);
                var supersedes = ValidateRulingStringArray(entry, "supersedes", 32, 100);
                if (supersedes.Contains(id, StringComparer.OrdinalIgnoreCase))
                    throw new ArgumentException($"规则裁定 {id} 不能替代自身");
            }
        }
        catch (JsonException error) { throw new ArgumentException($"规则裁定 JSON 无效：{error.Message}"); }
    }

    /// <summary>
    /// Produces the immutable player-facing snapshot. Draft rows remain intact so an
    /// administrator can continue reviewing them after publishing confirmed rows.
    /// </summary>
    internal string PreparePublicContentValue(string key, string value)
    {
        var rulings = string.Equals(key, "rules.rulings", StringComparison.OrdinalIgnoreCase);
        var center = string.Equals(key, "rules.center", StringComparison.OrdinalIgnoreCase);
        if (!rulings && !center) return value;
        if (rulings) value = NormalizeRuleRulingProducts(key, value);
        if (rulings) ValidateRuleRulings(value, false);
        else ValidateRuleCenter(value);
        if (string.IsNullOrWhiteSpace(value)) return value;
        try
        {
            using var document = JsonDocument.Parse(value);
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = rulings ? RulingJson.Encoder : null }))
            {
                writer.WriteStartObject();
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    var filteredCollection = rulings
                        ? string.Equals(property.Name, "entries", StringComparison.Ordinal)
                        : property.Name is "coreBlocks" or "quickStart" or "terms" or "tournament" or "versions";
                    if (!filteredCollection)
                    {
                        property.Value.WriteTo(writer);
                        continue;
                    }
                    writer.WriteStartArray();
                    foreach (var entry in property.Value.EnumerateArray())
                    {
                        var status = entry.TryGetProperty("status", out var statusValue) && statusValue.ValueKind == JsonValueKind.String
                            ? statusValue.GetString() : null;
                        if (rulings ? string.Equals(status, "published", StringComparison.Ordinal)
                            : !string.Equals(status, "pending", StringComparison.Ordinal) && !string.Equals(status, "superseded", StringComparison.Ordinal))
                            entry.WriteTo(writer);
                    }
                    writer.WriteEndArray();
                }
                writer.WriteEndObject();
            }
            return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
        }
        catch (JsonException error) { throw new ArgumentException($"规则裁定 JSON 无效：{error.Message}"); }
    }

    internal string ProjectEffectiveRuleContent(string key, string value, DateTimeOffset observedAt)
    {
        value = NormalizeRuleRulingProducts(key, value);
        var collections = string.Equals(key, "rules.rulings", StringComparison.OrdinalIgnoreCase)
            ? new[] { "entries" }
            : string.Equals(key, "rules.center", StringComparison.OrdinalIgnoreCase)
                ? new[] { "coreBlocks", "quickStart", "terms", "tournament", "versions" }
                : [];
        if (collections.Length == 0 || string.IsNullOrWhiteSpace(value)) return value;
        try
        {
            var root = JsonNode.Parse(value) as JsonObject;
            if (root is null) return value;
            var changed = false;
            foreach (var collection in collections)
            {
                if (root[collection] is not JsonArray rows) continue;
                var effective = new JsonArray();
                foreach (var row in rows.OfType<JsonObject>())
                {
                    var transition = ParseRuleEffectiveAt(row["effectiveAt"]?.GetValue<string>());
                    if (transition.HasValue && transition.Value > observedAt)
                    {
                        changed = true;
                        continue;
                    }
                    effective.Add(row.DeepClone());
                }
                if (changed) root[collection] = effective;
            }
            return changed ? SerializeRuleDocument(key, root) : value;
        }
        catch (JsonException) { return value; }
        catch (InvalidOperationException) { return value; }
    }

    private DateTimeOffset? NextRuleContentTransitionLocked(DateTimeOffset observedAt)
    {
        var candidates = new List<DateTimeOffset>();
        foreach (var key in new[] { "rules.rulings", "rules.center" })
        {
            var value = _data.ContentEntries.FirstOrDefault(row => string.Equals(row.Key, key,
                StringComparison.OrdinalIgnoreCase))?.PublishedValue ?? _data.Content.GetValueOrDefault(key, string.Empty);
            if (string.IsNullOrWhiteSpace(value)) continue;
            try
            {
                using var document = JsonDocument.Parse(value);
                foreach (var collection in key == "rules.rulings"
                             ? new[] { "entries" }
                             : new[] { "coreBlocks", "quickStart", "terms", "tournament", "versions" })
                {
                    if (!document.RootElement.TryGetProperty(collection, out var rows) || rows.ValueKind != JsonValueKind.Array)
                        continue;
                    foreach (var row in rows.EnumerateArray())
                    {
                        var status = row.TryGetProperty("status", out var statusValue) && statusValue.ValueKind == JsonValueKind.String
                            ? statusValue.GetString() : "published";
                        if (!string.Equals(status, "published", StringComparison.Ordinal)) continue;
                        if (!row.TryGetProperty("effectiveAt", out var effectiveAt) || effectiveAt.ValueKind != JsonValueKind.String)
                            continue;
                        var transition = ParseRuleEffectiveAt(effectiveAt.GetString());
                        if (transition.HasValue && transition.Value > observedAt)
                            candidates.Add(transition.Value);
                    }
                }
            }
            catch (JsonException) { }
        }
        return candidates.Count == 0 ? null : candidates.Min();
    }

    internal static DateTimeOffset? ParseRuleEffectiveAt(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (DateOnly.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
            return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(8));
        return DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed : null;
    }

    private void ValidateRuleCenter(string value)
    {
        if (value.Length > 250_000) throw new ArgumentException("规则中心内容超过 250KB 限制");
        if (string.IsNullOrWhiteSpace(value)) return;
        try
        {
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new ArgumentException("规则中心必须是 JSON 对象");
            var schemaVersion = RuleContentSchemaVersion(root);
            ValidateRuleCenterBlocks(root, "coreBlocks", 300, schemaVersion);
            ValidateRuleCenterEntries(root, "quickStart", 40, schemaVersion);
            ValidateRuleCenterEntries(root, "terms", 100, schemaVersion);
            ValidateRuleCenterEntries(root, "tournament", 100, schemaVersion);
            ValidateRuleCenterVersions(root, "versions", 100, schemaVersion);
        }
        catch (JsonException error) { throw new ArgumentException($"规则中心 JSON 无效：{error.Message}"); }
    }

    private void ValidateRuleCenterBlocks(JsonElement root, string property, int maximum, int schemaVersion)
    {
        if (!root.TryGetProperty(property, out var rows) || rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > maximum)
            throw new ArgumentException($"规则中心字段 {property} 必须是最多 {maximum} 项的数组");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object) throw new ArgumentException($"规则中心字段 {property} 的每项必须是对象");
            if (!row.TryGetProperty("page", out var page) || page.ValueKind != JsonValueKind.String ||
                (page.GetString()?.Length ?? 0) > 20)
                throw new ArgumentException("规则中心字段 page 必须是最多 20 个字符的文本，可留空");
            if (schemaVersion >= 2)
            {
                var id = RequireRulingText(row, "id", 100);
                if (!id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.'))
                    throw new ArgumentException("核心规则块 id 只能使用英文、数字、连字符、下划线或句点");
                if (!ids.Add(id)) throw new ArgumentException($"核心规则块 id 重复：{id}");
                RequireRulingChoice(row, "status", ["published", "pending", "superseded"]);
            }
            else if (row.TryGetProperty("id", out var legacyId) && legacyId.ValueKind is not JsonValueKind.Null)
            {
                var id = RequireRulingText(row, "id", 100);
                if (!ids.Add(id)) throw new ArgumentException($"核心规则块 id 重复：{id}");
            }
            ValidateOptionalRulingText(row, "topic", 100);
            ValidateOptionalRulingText(row, "chapter", 100);
            if (row.TryGetProperty("mediaAssetId", out var mediaAssetId) && mediaAssetId.ValueKind is not JsonValueKind.Null)
            {
                if (mediaAssetId.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(mediaAssetId.GetString()))
                    throw new ArgumentException("核心规则块 mediaAssetId 必须是有效素材 ID");
                var media = ActiveMedia(mediaAssetId.GetString());
                if (media is null || media.Kind != "rule")
                    throw new ArgumentException("核心规则块图片必须引用仍有效的规则素材");
            }
            ValidateOptionalRuleEffectiveAt(row);
            RequireRulingText(row, "text", 12_000);
        }
    }

    private string HydrateRuleCenterMedia(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        try
        {
            if (JsonNode.Parse(value) is not JsonObject root || root["coreBlocks"] is not JsonArray blocks) return value;
            var changed = false;
            foreach (var block in blocks.OfType<JsonObject>())
            {
                var media = ActiveMedia(block["mediaAssetId"]?.GetValue<string>());
                if (media is null || media.Kind != "rule") continue;
                block["image"] = new JsonObject
                {
                    ["id"] = media.Id,
                    ["altText"] = media.AltText,
                    ["desktopUrl"] = SiteMediaUrl(media.Id),
                    ["mobileUrl"] = SiteMediaUrl(media.Id, "mobile"),
                    ["thumbnailUrl"] = SiteMediaUrl(media.Id, "thumbnail"),
                    ["desktopWidth"] = media.DesktopWidth,
                    ["desktopHeight"] = media.DesktopHeight,
                    ["mobileWidth"] = media.MobileWidth,
                    ["mobileHeight"] = media.MobileHeight,
                };
                changed = true;
            }
            return changed ? root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) : value;
        }
        catch (JsonException) { return value; }
        catch (InvalidOperationException) { return value; }
    }

    private static void ValidateRuleCenterEntries(JsonElement root, string property, int maximum, int schemaVersion)
    {
        if (!root.TryGetProperty(property, out var rows) || rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > maximum)
            throw new ArgumentException($"规则中心字段 {property} 必须是最多 {maximum} 项的数组");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object) throw new ArgumentException($"规则中心字段 {property} 的每项必须是对象");
            var id = RequireRulingText(row, "id", 100);
            if (!ids.Add(id)) throw new ArgumentException($"规则中心字段 {property} 含重复 ID：{id}");
            RequireRulingText(row, "title", 300);
            RequireRulingText(row, "body", 12_000);
            RequireRulingText(row, "sourceRef", 300);
            if (schemaVersion >= 2) RequireRulingChoice(row, "status", ["published", "pending", "superseded"]);
            else ValidateOptionalRulingChoice(row, "status", ["published", "pending", "superseded"]);
            ValidateOptionalRuleEffectiveAt(row);
            ValidateRulingStringArray(row, "tags", 32, 80);
        }
    }

    private static void ValidateRuleCenterVersions(JsonElement root, string property, int maximum, int schemaVersion)
    {
        if (!root.TryGetProperty(property, out var rows) || rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > maximum)
            throw new ArgumentException($"规则中心字段 {property} 必须是最多 {maximum} 项的数组");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object) throw new ArgumentException($"规则中心字段 {property} 的每项必须是对象");
            var id = RequireRulingText(row, "id", 100);
            if (!ids.Add(id)) throw new ArgumentException($"规则中心字段 {property} 含重复 ID：{id}");
            RequireRulingText(row, "title", 300);
            RequireRulingText(row, "kind", 80);
            RequireRulingText(row, "sourceRef", 300);
            if (schemaVersion >= 2) RequireRulingChoice(row, "status", ["published", "pending"]);
            else ValidateOptionalRulingChoice(row, "status", ["published", "pending"]);
            RequireRulingText(row, "summary", 12_000);
            ValidateOptionalRulingText(row, "version", 100);
            ValidateOptionalRulingText(row, "recordedAt", 40);
            ValidateOptionalRuleEffectiveAt(row);
        }
    }

    private static void ValidateOptionalRulingText(JsonElement entry, string property, int maximum)
    {
        if (!entry.TryGetProperty(property, out var value) || value.ValueKind is JsonValueKind.Null) return;
        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()) ||
            (value.GetString()?.Length ?? 0) > maximum)
            throw new ArgumentException($"规则中心字段 {property} 必须是长度为 1 至 {maximum} 的文本");
    }

    private static void ValidateOptionalRuleEffectiveAt(JsonElement entry)
    {
        if (!entry.TryGetProperty("effectiveAt", out var value) || value.ValueKind is JsonValueKind.Null) return;
        var text = RequireRulingText(entry, "effectiveAt", 40);
        if (!ParseRuleEffectiveAt(text).HasValue)
            throw new ArgumentException("规则中心字段 effectiveAt 必须是有效日期");
    }

    private static int RuleContentSchemaVersion(JsonElement root)
    {
        if (!root.TryGetProperty("schemaVersion", out var value)) return 1;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var version) || version is < 1 or > 2)
            throw new ArgumentException("规则内容 schemaVersion 仅支持 1 或 2");
        return version;
    }

    private static void ValidateOptionalRulingChoice(JsonElement entry, string property, IReadOnlyList<string> allowed)
    {
        if (!entry.TryGetProperty(property, out var value) || value.ValueKind is JsonValueKind.Null) return;
        RequireRulingChoice(entry, property, allowed);
    }

    private static string RequireRulingText(JsonElement entry, string property, int maximum)
    {
        if (!entry.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()) || (value.GetString()?.Length ?? 0) > maximum)
            throw new ArgumentException($"规则裁定字段 {property} 必须是长度为 1 至 {maximum} 的文本");
        return value.GetString()!.Trim();
    }

    private static string RequireRulingChoice(JsonElement entry, string property, IReadOnlyList<string> allowed)
    {
        var value = RequireRulingText(entry, property, 40);
        if (!allowed.Contains(value, StringComparer.Ordinal))
            throw new ArgumentException($"规则裁定字段 {property} 不支持值 {value}");
        return value;
    }

    private static IReadOnlyList<string> ValidateRulingStringArray(JsonElement entry, string property, int maximumItems, int maximumLength)
    {
        if (!entry.TryGetProperty(property, out var values) || values.ValueKind != JsonValueKind.Array ||
            values.GetArrayLength() > maximumItems)
            throw new ArgumentException($"规则裁定字段 {property} 必须是最多 {maximumItems} 项的数组");
        var result = new List<string>();
        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()) ||
                (value.GetString()?.Length ?? 0) > maximumLength)
                throw new ArgumentException($"规则裁定字段 {property} 只能包含长度为 1 至 {maximumLength} 的文本");
            result.Add(value.GetString()!.Trim());
        }
        return result;
    }

    internal string SiteMediaUrl(string? id, string variant = "desktop")
    {
        if (string.IsNullOrWhiteSpace(id)) return string.Empty;
        var row = ActiveMedia(id);
        if (row is null) return string.Empty;
        var hash = variant switch
        {
            "mobile" => row.MobileHash, "thumbnail" => row.ThumbnailHash, _ => row.DesktopHash,
        };
        return $"/api/site/media/{Uri.EscapeDataString(row.Id)}/{variant}/{hash}.webp";
    }

    private SiteCategoryRow? FindCategory(string kind, string? id, string? name, bool includeInactive)
    {
        var query = _data.SiteCategories.Where(item => item.Kind == NormalizeSiteKind(kind) &&
            (includeInactive || item.Active));
        if (!string.IsNullOrWhiteSpace(id))
            return query.FirstOrDefault(item => item.Id == id.Trim());
        if (!string.IsNullOrWhiteSpace(name))
            return query.FirstOrDefault(item => string.Equals(item.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        return query.OrderBy(item => item.SortOrder).ThenBy(item => item.Name).FirstOrDefault();
    }

    private SiteMediaRow? ActiveMedia(string? id)
        => string.IsNullOrWhiteSpace(id) ? null : _data.SiteMedia.FirstOrDefault(item => item.Id == id.Trim() && item.DeletedAt is null);

    internal static string NormalizeSiteKind(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return normalized is "news" or "video" or "product" ? normalized : "news";
    }

    internal static string RequireSiteKind(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return normalized is "news" or "video" or "product" ? normalized :
            throw new ArgumentException("内容类型必须是 news、video 或 product");
    }

    private static string NormalizeMediaKind(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return MediaPolicies.ContainsKey(normalized ?? string.Empty) ? normalized! :
            throw new ArgumentException("素材类型必须是 hero、news、article、rule、card-art、video 或 product");
    }

    private L12SiteCategoryView ToSiteCategoryView(SiteCategoryRow row) => new(row.Id, row.Kind, row.Name,
        row.Slug, row.SortOrder, row.Active, row.Version, SiteCategoryReferenceCount(row.Id));

    private L12SiteMediaView ToSiteMediaView(SiteMediaRow row)
        => CreateSiteMediaView(row, SiteMediaReferenceCount(row.Id));

    private L12SiteMediaView CreateSiteMediaView(SiteMediaRow row, int referenceCount)
        => new(row.Id, row.Kind, row.AltText, row.FocalX, row.FocalY, row.OriginalFormat, row.ContentHash,
            SiteMediaUrl(row.Id), SiteMediaUrl(row.Id, "mobile"), SiteMediaUrl(row.Id, "thumbnail"),
            row.DesktopWidth, row.DesktopHeight, row.MobileWidth, row.MobileHeight, row.ThumbnailWidth,
            row.ThumbnailHeight, row.OriginalBytes, row.DeliveryBytes, ArticleAccountName(row.CreatedByAccountId),
            row.CreatedAt, referenceCount, row.DesktopAltText, row.MobileAltText,
            row.ThumbnailAltText, row.IndependentVariants, row.IsAnimated);

    private IReadOnlyList<L12SiteMediaView> CreateSiteMediaViews(SiteMediaRow[] rows)
    {
        if (rows.Length == 0) return [];
        // Request-local projection only. DeleteSiteMedia still performs its fresh
        // authoritative single-ID check; no counts escape this gate as a cache.
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows) counts.TryAdd(row.Id, 0);
        SiteMediaReferenceScanObserver?.Invoke();
        foreach (var article in _data.Articles)
        {
            Add(article.MediaAssetId); Json(article.Body);
            if (article.Published is { } published) { Add(published.MediaAssetId); Json(published.Body); }
            foreach (var revision in article.Revisions) { Add(revision.MediaAssetId); Json(revision.Body); }
        }
        foreach (var entry in _data.ContentEntries) { Json(entry.DraftValue); Json(entry.PublishedValue); }
        foreach (var version in _data.ContentVersions) Json(version.Value);
        foreach (var art in _data.AlternateArts) Add(art.MediaAssetId);
        foreach (var metadata in _data.AlternateArtMetadata) Add(metadata.ImageMediaAssetId);
        return rows.Select(row => CreateSiteMediaView(row, counts[row.Id])).ToArray();

        void Add(string? id)
        {
            if (id is not null && counts.TryGetValue(id, out var value)) counts[id] = checked(value + 1);
        }
        void Json(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            // Preserve the legacy raw Ordinal Contains prefilter, including its
            // escaped-ID behavior. Values count occurrences, not documents/keys.
            HashSet<string>? found = null;
            foreach (var id in counts.Keys)
                if (json.Contains(id, StringComparison.Ordinal)) (found ??= new(StringComparer.Ordinal)).Add(id);
            if (found is null) return;
            HashSet<string> eligible = found;
            try
            {
                SiteMediaReferenceJsonParseObserver?.Invoke();
                using var document = JsonDocument.Parse(json);
                Visit(document.RootElement);
            }
            catch (JsonException) { }

            void Visit(JsonElement element)
            {
                if (element.ValueKind == JsonValueKind.String)
                {
                    if (element.GetString() is { } id && eligible.Contains(id)) Add(id);
                }
                else if (element.ValueKind == JsonValueKind.Array)
                    foreach (var item in element.EnumerateArray()) Visit(item);
                else if (element.ValueKind == JsonValueKind.Object)
                    foreach (var item in element.EnumerateObject()) Visit(item.Value);
            }
        }
    }

    private L12SiteMediaEmbedView ToSiteMediaEmbedView(SiteMediaRow row)
        => new(row.Id, row.AltText, SiteMediaUrl(row.Id), SiteMediaUrl(row.Id, "mobile"),
            SiteMediaUrl(row.Id, "thumbnail"), row.DesktopWidth, row.DesktopHeight,
            row.MobileWidth, row.MobileHeight);

    private int SiteCategoryReferenceCount(string id)
        => _data.Articles.Sum(row => (row.CategoryId == id ? 1 : 0) + (row.Published?.CategoryId == id ? 1 : 0) +
            row.Revisions.Count(revision => revision.CategoryId == id));

    // Numeric-only local regression probes; never serialized or exposed by HTTP.
    internal Action? SiteMediaReferenceScanObserver { get; set; }
    internal Action? SiteMediaReferenceJsonParseObserver { get; set; }

    private int SiteMediaReferenceCount(string id)
    {
        SiteMediaReferenceScanObserver?.Invoke();
        var count = _data.Articles.Sum(row => (row.MediaAssetId == id ? 1 : 0) +
            CountJsonString(row.Body, id) + (row.Published?.MediaAssetId == id ? 1 : 0) +
            CountJsonString(row.Published?.Body, id) + row.Revisions.Sum(revision =>
                (revision.MediaAssetId == id ? 1 : 0) + CountJsonString(revision.Body, id)));
        count += _data.ContentEntries.Sum(entry => CountJsonString(entry.DraftValue, id) +
            CountJsonString(entry.PublishedValue, id));
        count += _data.ContentVersions.Sum(version => CountJsonString(version.Value, id));
        return count + _data.AlternateArts.Count(row => row.MediaAssetId == id)
            + _data.AlternateArtMetadata.Count(row => row.ImageMediaAssetId == id);
    }

    private void MigrateCategoryReferences(SiteCategoryRow source, SiteCategoryRow target)
    {
        foreach (var row in _data.Articles)
        {
            if (row.CategoryId == source.Id) { row.CategoryId = target.Id; row.Category = target.Name; row.Revision++; }
            if (row.Published?.CategoryId == source.Id)
            {
                row.Published.CategoryId = target.Id;
                row.Published.Category = target.Name;
            }
            foreach (var revision in row.Revisions.Where(item => item.CategoryId == source.Id))
            {
                revision.CategoryId = target.Id;
                revision.Category = target.Name;
            }
        }
    }

    private void RefreshCategoryReferenceNames(SiteCategoryRow category)
    {
        foreach (var row in _data.Articles)
        {
            if (row.CategoryId == category.Id) row.Category = category.Name;
            if (row.Published?.CategoryId == category.Id) row.Published.Category = category.Name;
            foreach (var revision in row.Revisions.Where(item => item.CategoryId == category.Id))
                revision.Category = category.Name;
        }
    }

    private int CountJsonString(string? json, string expected)
    {
        if (string.IsNullOrWhiteSpace(json) || !json.Contains(expected, StringComparison.Ordinal)) return 0;
        try
        {
            SiteMediaReferenceJsonParseObserver?.Invoke();
            using var document = JsonDocument.Parse(json);
            return CountJsonString(document.RootElement, expected);
        }
        catch (JsonException) { return 0; }
    }

    private static int CountJsonString(JsonElement element, string expected)
    {
        if (element.ValueKind == JsonValueKind.String)
            return string.Equals(element.GetString(), expected, StringComparison.Ordinal) ? 1 : 0;
        if (element.ValueKind == JsonValueKind.Array)
            return element.EnumerateArray().Sum(item => CountJsonString(item, expected));
        if (element.ValueKind == JsonValueKind.Object)
            return element.EnumerateObject().Sum(item => CountJsonString(item.Value, expected));
        return 0;
    }

    private static IEnumerable<string> SiteContentMediaIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("heroSlides", out var slides) || slides.ValueKind != JsonValueKind.Array)
                return [];
            return slides.EnumerateArray().Select(item => JsonString(item, "mediaAssetId"))
                .Where(item => !string.IsNullOrWhiteSpace(item)).ToArray();
        }
        catch (JsonException) { return []; }
    }

    private sealed record PendingMediaFile(byte[] Bytes, string Hash, string Extension);
    private sealed record PreparedMediaFile(string Temp, string Destination, string FileName);
    private sealed record PreparedMediaGroup(IReadOnlyList<string> Files, IReadOnlyList<PreparedMediaFile> Pending);

    private PreparedMediaGroup PrepareImmutableMediaGroup(params PendingMediaFile[] inputs)
    {
        Directory.CreateDirectory(SiteMediaRoot);
        var fileNames = inputs.Select(item => item.Hash + item.Extension).ToArray();
        var pending = new List<PreparedMediaFile>();
        var prepared = new PreparedMediaGroup(fileNames, pending);
        try
        {
            foreach (var item in inputs.GroupBy(item => item.Hash + item.Extension, StringComparer.Ordinal)
                         .Select(group => group.First()))
            {
                var fileName = item.Hash + item.Extension;
                var destination = Path.Combine(SiteMediaRoot, fileName);
                var temp = Path.Combine(SiteMediaRoot, $".{Guid.NewGuid():N}.upload");
                // Register before CreateNew: even a partially failed write is ours to clean.
                // Always stage our payload; another request may roll back an existing hash.
                pending.Add(new(temp, destination, fileName));
                StorageFailureInjector?.Invoke("before-site-media-file-write");
                using var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(item.Bytes);
                StorageFailureInjector?.Invoke("after-site-media-file-write");
            }
            return prepared;
        }
        catch
        {
            DeletePreparedMediaFiles(prepared);
            throw;
        }
    }

    private static void PublishImmutableMediaGroup(PreparedMediaGroup prepared)
    {
        foreach (var item in prepared.Pending)
        {
            try
            {
                File.Move(item.Temp, item.Destination, false);
            }
            catch (IOException) when (File.Exists(item.Destination))
            {
                File.Delete(item.Temp);
            }
        }
    }

    private static void DeletePreparedMediaFiles(PreparedMediaGroup prepared)
    {
        foreach (var item in prepared.Pending)
            if (File.Exists(item.Temp)) File.Delete(item.Temp);
    }

    private static void RollBackNewMediaFiles(IEnumerable<string> publishedSharedFiles)
    {
        // Legacy Modian rollback hook: deliberately RETAINS all published hash files.
        // Neither _gate nor a fresh reference snapshot proves cross-Store ownership:
        // another writer may already reference the hash or commit immediately afterward.
        // Only request-private .upload files are safe to delete in DeletePreparedMediaFiles.
        // Published leftovers require the existing controlled storage-maintenance boundary.
        _ = publishedSharedFiles;
    }

    private static string ContentHash(byte[] bytes)
        => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static void ValidateUploadBytes(byte[] bytes, string label, int maxBytes)
    {
        if (bytes.Length == 0) throw new ArgumentException($"{label}不能为空");
        if (bytes.Length > maxBytes) throw new ArgumentException($"{label}超过 {maxBytes / 1024 / 1024}MB 限制");
    }

    private static string DetectImageFormat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff)
            return "image/jpeg";
        if (bytes.Length >= 16 && bytes.Slice(4, 4).SequenceEqual("ftyp"u8) &&
            (bytes.Slice(8, 4).SequenceEqual("avif"u8) || bytes.Slice(8, 4).SequenceEqual("avis"u8)))
            return "image/avif";
        return "application/octet-stream";
    }

    private static byte[] SanitizeDeliveryWebp(byte[] bytes, int? expectedWidth, int? expectedHeight,
        string label, bool allowAnimation = false)
    {
        if (DetectImageFormat(bytes) != "image/webp") throw new ArgumentException($"{label}必须是真实 WebP 文件");
        if (IsAnimatedWebp(bytes))
        {
            if (!allowAnimation) throw new ArgumentException($"{label}不能是动画 WebP");
            ValidateAnimatedWebp(bytes, label);
            return bytes;
        }
        var sanitized = StripWebpMetadata(bytes, label);
        var dimensions = ReadWebpDimensions(sanitized);
        if (expectedWidth.HasValue && expectedHeight.HasValue &&
            (dimensions.Width != expectedWidth.Value || dimensions.Height != expectedHeight.Value))
            throw new ArgumentException($"{label}尺寸必须为 {expectedWidth}×{expectedHeight}，实际为 {dimensions.Width}×{dimensions.Height}");
        return sanitized;
    }

    private static bool IsAnimatedWebp(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 20 || !bytes[..4].SequenceEqual("RIFF"u8) ||
            !bytes.Slice(8, 4).SequenceEqual("WEBP"u8))
            return false;
        var declaredLength = (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4, 4)) + 8;
        if (declaredLength != bytes.Length) return false;
        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunk = Encoding.ASCII.GetString(bytes.Slice(offset, 4));
            var chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset + 4, 4));
            var next = (long)offset + 8 + chunkLength + (chunkLength & 1);
            if (next > bytes.Length) return false;
            if (chunk is "ANIM" or "ANMF") return true;
            offset = checked((int)next);
        }
        return false;
    }

    private static void ValidateAnimatedWebp(ReadOnlySpan<byte> bytes, string label)
    {
        if (bytes.Length < 30) throw new ArgumentException($"{label}的动画 WebP 文件头不完整");
        var hasAnimationFlag = false;
        var hasAnimationControl = false;
        var hasFrame = false;
        var frameCount = 0;
        var totalDurationMs = 0;
        var offset = 12;
        while (offset < bytes.Length)
        {
            if (offset + 8 > bytes.Length) throw new ArgumentException($"{label}的动画 WebP 区块头不完整");
            var chunk = Encoding.ASCII.GetString(bytes.Slice(offset, 4));
            var chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset + 4, 4));
            var next = (long)offset + 8 + chunkLength + (chunkLength & 1);
            if (next > bytes.Length) throw new ArgumentException($"{label}的动画 WebP 区块长度无效");
            var payload = bytes.Slice(offset + 8, checked((int)chunkLength));
            if (chunk == "VP8X")
            {
                if (payload.Length != 10 || (payload[0] & 0x02) == 0)
                    throw new ArgumentException($"{label}缺少有效的动画标志");
                hasAnimationFlag = true;
            }
            else if (chunk == "ANIM")
            {
                if (payload.Length != 6) throw new ArgumentException($"{label}的动画控制区块无效");
                hasAnimationControl = true;
            }
            else if (chunk == "ANMF")
            {
                if (payload.Length < 16) throw new ArgumentException($"{label}的动画帧区块无效");
                hasFrame = true;
                frameCount++;
                totalDurationMs += payload[12] | (payload[13] << 8) | (payload[14] << 16);
                if (frameCount > SiteMediaMaxAnimatedFrames || totalDurationMs > SiteMediaMaxAnimatedDurationMs)
                    throw new ArgumentException($"{label}最多支持 {SiteMediaMaxAnimatedFrames} 帧和 {SiteMediaMaxAnimatedDurationMs / 1000} 秒");
            }
            else if (chunk is not ("ICCP" or "EXIF" or "XMP " or "ALPH" or "VP8 " or "VP8L"))
                throw new ArgumentException($"{label}包含不支持的 WebP 区块");
            offset = checked((int)next);
        }
        if (!hasAnimationFlag || !hasAnimationControl || !hasFrame)
            throw new ArgumentException($"{label}不是完整的动画 WebP");
    }

    private static byte[] StripWebpMetadata(ReadOnlySpan<byte> bytes, string label)
    {
        if (bytes.Length < 20) throw new ArgumentException($"{label}的 WebP 文件头不完整");
        var declaredLength = (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4, 4)) + 8;
        if (declaredLength != bytes.Length) throw new ArgumentException($"{label}的 RIFF 长度无效");
        var chunks = new List<(string Type, byte[] Payload)>();
        var offset = 12;
        while (offset < bytes.Length)
        {
            if (offset + 8 > bytes.Length) throw new ArgumentException($"{label}的 WebP 区块头不完整");
            var chunk = Encoding.ASCII.GetString(bytes.Slice(offset, 4));
            var chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset + 4, 4));
            var next = (long)offset + 8 + chunkLength + (chunkLength & 1);
            if (next > bytes.Length) throw new ArgumentException($"{label}的 WebP 区块长度无效");
            if (chunk is "ANIM" or "ANMF") throw new ArgumentException($"{label}不能是动画 WebP");
            if (chunk is not ("EXIF" or "XMP " or "ICCP"))
            {
                var payload = bytes.Slice(offset + 8, checked((int)chunkLength)).ToArray();
                if (chunk == "VP8X")
                {
                    if (payload.Length != 10) throw new ArgumentException($"{label}的 VP8X 区块长度无效");
                    if ((payload[0] & 0x02) != 0) throw new ArgumentException($"{label}不能是动画 WebP");
                    payload[0] &= 0x10; // 只保留透明通道标志；ICC、EXIF、XMP 与保留位全部归零。
                }
                if (chunk is "VP8X" or "ALPH" or "VP8 " or "VP8L") chunks.Add((chunk, payload));
            }
            offset = checked((int)next);
        }
        if (chunks.Count == 0) throw new ArgumentException($"{label}不包含可识别的 WebP 图像区块");

        var resultLength = 12 + chunks.Sum(chunk => 8 + chunk.Payload.Length + (chunk.Payload.Length & 1));
        var result = new byte[resultLength];
        "RIFF"u8.CopyTo(result);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), checked((uint)(result.Length - 8)));
        "WEBP"u8.CopyTo(result.AsSpan(8, 4));
        var resultOffset = 12;
        foreach (var chunk in chunks)
        {
            Encoding.ASCII.GetBytes(chunk.Type).CopyTo(result, resultOffset);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(resultOffset + 4, 4),
                checked((uint)chunk.Payload.Length));
            chunk.Payload.CopyTo(result, resultOffset + 8);
            resultOffset += 8 + chunk.Payload.Length + (chunk.Payload.Length & 1);
        }
        return result;
    }

    private static (int Width, int Height) ReadWebpDimensions(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 30) throw new ArgumentException("WebP 文件头不完整");
        var chunk = bytes.Slice(12, 4);
        if (chunk.SequenceEqual("VP8X"u8))
        {
            var width = 1 + bytes[24] + (bytes[25] << 8) + (bytes[26] << 16);
            var height = 1 + bytes[27] + (bytes[28] << 8) + (bytes[29] << 16);
            return (width, height);
        }
        if (chunk.SequenceEqual("VP8 "u8) && bytes.Length >= 30 && bytes.Slice(23, 3).SequenceEqual(new byte[] { 0x9d, 0x01, 0x2a }))
            return (BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(26, 2)) & 0x3fff,
                BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(28, 2)) & 0x3fff);
        if (chunk.SequenceEqual("VP8L"u8) && bytes[20] == 0x2f)
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(21, 4));
            return ((int)(bits & 0x3fff) + 1, (int)((bits >> 14) & 0x3fff) + 1);
        }
        throw new ArgumentException("无法读取 WebP 尺寸");
    }

    private static void ValidateJsonString(JsonElement element, string property, int maxLength)
    {
        if (!element.TryGetProperty(property, out var value)) return;
        if (value.ValueKind != JsonValueKind.String || (value.GetString()?.Length ?? 0) > maxLength)
            throw new ArgumentException($"字段 {property} 必须是长度不超过 {maxLength} 的文本");
    }

    private static void ValidateHeroCopyString(JsonElement element, string property, int maxLength)
    {
        ValidateJsonString(element, property, maxLength);
        var value = JsonString(element, property);
        if (value.Any(character => char.IsControl(character) && character is not ('\r' or '\n')))
            throw new ArgumentException($"轮播字段 {property} 只能使用可见字符和手动换行");
    }

    private static string JsonString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty : string.Empty;

    private static void ValidateOptionalSiteUrl(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        if (value.StartsWith('/') && !value.StartsWith("//")) return;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new ArgumentException($"{label}必须是站内路径或 http(s) 地址");
    }

    private static string NormalizeSiteSlug(string? value, string fallback)
    {
        var source = string.IsNullOrWhiteSpace(value) ? fallback : value;
        var slug = new string(source.Trim().ToLowerInvariant().Select(character =>
            char.IsLetterOrDigit(character) || character == '-' ? character : '-').ToArray()).Trim('-');
        while (slug.Contains("--", StringComparison.Ordinal)) slug = slug.Replace("--", "-", StringComparison.Ordinal);
        return string.IsNullOrWhiteSpace(slug) ? Guid.NewGuid().ToString("N")[..12] : LimitSiteText(slug, 80);
    }

    private static string LimitSiteText(string? value, int maxLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        return normalized[..Math.Min(normalized.Length, maxLength)];
    }

    private static void NormalizeSiteMedia(SiteMediaRow row)
    {
        row.Id = string.IsNullOrWhiteSpace(row.Id) ? Guid.NewGuid().ToString("N") : row.Id;
        row.Kind = row.Kind is { } kind && MediaPolicies.ContainsKey(kind) ? kind : "news";
        row.AltText ??= string.Empty;
        row.DesktopAltText = string.IsNullOrWhiteSpace(row.DesktopAltText) ? row.AltText : row.DesktopAltText;
        row.MobileAltText = string.IsNullOrWhiteSpace(row.MobileAltText) ? row.AltText : row.MobileAltText;
        row.ThumbnailAltText = string.IsNullOrWhiteSpace(row.ThumbnailAltText) ? row.AltText : row.ThumbnailAltText;
        row.OriginalFileName ??= string.Empty;
        row.OriginalFormat ??= "image/webp";
        row.OriginalFile ??= string.Empty;
        row.OriginalHash ??= string.Empty;
        row.ContentHash = string.IsNullOrWhiteSpace(row.ContentHash) ? row.OriginalHash : row.ContentHash;
        row.DesktopFile ??= string.Empty;
        row.DesktopHash ??= string.Empty;
        row.MobileFile ??= string.Empty;
        row.MobileHash ??= string.Empty;
        row.ThumbnailFile ??= string.Empty;
        row.ThumbnailHash ??= string.Empty;
        if (row.CreatedAt == default) row.CreatedAt = DateTimeOffset.UtcNow;
    }

    private static void NormalizeSiteCategory(SiteCategoryRow row)
    {
        row.Id = string.IsNullOrWhiteSpace(row.Id) ? Guid.NewGuid().ToString("N") : row.Id;
        row.Kind = NormalizeSiteKind(row.Kind);
        row.Name ??= string.Empty;
        row.Slug = NormalizeSiteSlug(row.Slug, row.Name);
        if (row.Version < 1) row.Version = 1;
    }
}
