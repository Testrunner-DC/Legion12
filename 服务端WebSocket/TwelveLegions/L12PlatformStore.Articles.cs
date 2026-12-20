using System.Text.Json;

namespace TwelveLegions.Server;

public sealed record L12ArticleDraft(
    string? Id,
    string Title,
    string Summary,
    string Body,
    string Category,
    string CoverUrl,
    string Link,
    string Slug,
    bool Pinned,
    DateTimeOffset? PublishAt,
    long? ExpectedRevision = null,
    string Kind = "news",
    string? CategoryId = null,
    string? MediaAssetId = null,
    int SortOrder = 0,
    string VideoAuthorName = "");

public sealed record L12ArticleView(
    string Id,
    string Title,
    string Summary,
    string Body,
    string Category,
    string CoverUrl,
    string Link,
    string Slug,
    bool Pinned,
    string Status,
    bool HasUnpublishedChanges,
    DateTimeOffset? PublishAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt,
    string Author,
    string UpdatedBy,
    string? PublishedBy,
    long Revision,
    string Kind = "news",
    string? CategoryId = null,
    string? MediaAssetId = null,
    int SortOrder = 0,
    IReadOnlyList<L12SiteMediaEmbedView>? BodyMedia = null,
    string VideoAuthorName = "");

public sealed record L12ArticleRevisionView(
    long Revision,
    string Action,
    string Title,
    string Summary,
    string Body,
    string Category,
    string CoverUrl,
    string Link,
    string Slug,
    bool Pinned,
    DateTimeOffset? PublishAt,
    string Actor,
    DateTimeOffset CreatedAt,
    string Kind = "news",
    string? CategoryId = null,
    string? MediaAssetId = null,
    int SortOrder = 0,
    string VideoAuthorName = "");

// Explicit list contract: never mistake a body preview for editable article content.
public sealed record L12ArticleSummaryView(string Id, string Title, string Summary, string BodyPreview,
    string Category, string CoverUrl, string Link, string Slug, bool Pinned, string Status,
    bool HasUnpublishedChanges, DateTimeOffset? PublishAt, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt, string Author, string UpdatedBy, string? PublishedBy, long Revision,
    string Kind, string? CategoryId, string? MediaAssetId, int SortOrder, string VideoAuthorName);

public sealed partial class L12PlatformStore
{

    private sealed class ArticlePublishedRow
    {
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Category { get; set; } = "官方公告";
        public string CoverUrl { get; set; } = string.Empty;
        public string Link { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public bool Pinned { get; set; }
        public DateTimeOffset PublishedAt { get; set; }
        public string PublishedByAccountId { get; set; } = string.Empty;
        public string Kind { get; set; } = "news";
        public string? CategoryId { get; set; }
        public string? MediaAssetId { get; set; }
        public int SortOrder { get; set; }
        public string VideoAuthorName { get; set; } = string.Empty;
    }

    private sealed class ArticleRevisionRow
    {
        public long Revision { get; set; }
        public string Action { get; set; } = "save-draft";
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Category { get; set; } = "官方公告";
        public string CoverUrl { get; set; } = string.Empty;
        public string Link { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public bool Pinned { get; set; }
        public DateTimeOffset? PublishAt { get; set; }
        public string ActorAccountId { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string Kind { get; set; } = "news";
        public string? CategoryId { get; set; }
        public string? MediaAssetId { get; set; }
        public int SortOrder { get; set; }
        public string VideoAuthorName { get; set; } = string.Empty;
    }

    private sealed class ArticleRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Category { get; set; } = "官方公告";
        public string CoverUrl { get; set; } = string.Empty;
        public string Link { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public bool Pinned { get; set; }
        public string Status { get; set; } = "draft";
        public bool HasUnpublishedChanges { get; set; } = true;
        public DateTimeOffset? PublishAt { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string CreatedByAccountId { get; set; } = string.Empty;
        public string UpdatedByAccountId { get; set; } = string.Empty;
        public long Revision { get; set; }
        public ArticlePublishedRow? Published { get; set; }
        public List<ArticleRevisionRow> Revisions { get; set; } = [];
        public string Kind { get; set; } = "news";
        public string? CategoryId { get; set; }
        public string? MediaAssetId { get; set; }
        public int SortOrder { get; set; }
        public string VideoAuthorName { get; set; } = string.Empty;
        public bool VideoAuthorRequired { get; set; }
        // 外部导入标识只保存在私有持久化行中，绝不投影到管理员或公开文章 API。
        public string? ImportProvider { get; set; }
        public string? ImportProjectId { get; set; }
        public string? ImportItemId { get; set; }
        public string? ImportSourceFingerprint { get; set; }
        public string? ImportProjectionFingerprint { get; set; }
        public DateTimeOffset? ImportedAt { get; set; }
    }

    private void EnsureArticleState()
    {
        lock (_gate)
        {
            if (_data.Articles.Count > 0) return;
            var legacy = _data.ContentEntries.FirstOrDefault(item =>
                string.Equals(item.Key, "news.entries", StringComparison.OrdinalIgnoreCase));
            var published = legacy?.PublishedValue ?? _data.Content.GetValueOrDefault("news.entries", string.Empty);
            var draft = legacy?.DraftValue ?? published;
            var changed = ImportLegacyArticles(published, true);
            changed |= ImportLegacyArticles(draft, false);
            if (changed) Save();
        }
    }

    private bool ImportLegacyArticles(string json, bool publishedSource)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array) return false;
            var changed = false;
            foreach (var element in document.RootElement.EnumerateArray())
            {
                var id = LegacyString(element, "id");
                if (string.IsNullOrWhiteSpace(id)) id = Guid.NewGuid().ToString("N");
                var row = _data.Articles.FirstOrDefault(item => item.Id == id);
                if (row is null)
                {
                    row = new ArticleRow { Id = id, CreatedAt = DateTimeOffset.UtcNow };
                    _data.Articles.Add(row);
                }
                row.Title = Limit(LegacyString(element, "title"), 180);
                row.Summary = Limit(LegacyString(element, "summary"), 600);
                row.Body = Limit(LegacyString(element, "body"), 100_000);
                row.Kind = "news";
                row.Category = NormalizeLegacyArticleCategory(LegacyString(element, "category"));
                row.CoverUrl = NormalizeOptionalUrl(LegacyString(element, "coverUrl"), "封面图片地址", allowRelative: true);
                row.Pinned = LegacyBool(element, "pinned");
                row.PublishAt = LegacyDate(element, "publishedAt");
                row.Slug = UniqueArticleSlug(row.Id, string.Empty);
                row.UpdatedAt = DateTimeOffset.UtcNow;
                row.Revision = Math.Max(1, row.Revision);
                var shouldPublish = publishedSource && LegacyBool(element, "published");
                if (shouldPublish)
                {
                    var publishedAt = row.PublishAt ?? DateTimeOffset.UtcNow;
                    row.Published = PublishedSnapshot(row, publishedAt, string.Empty);
                    row.Status = publishedAt > DateTimeOffset.UtcNow ? "scheduled" : "published";
                    row.HasUnpublishedChanges = false;
                }
                else if (row.Published is null)
                {
                    row.Status = "draft";
                    row.HasUnpublishedChanges = true;
                }
                else
                {
                    row.HasUnpublishedChanges = !MatchesPublished(row);
                }
                changed = true;
            }
            return changed;
        }
        catch (JsonException) { return false; }
    }

    public IReadOnlyList<L12ArticleView> PublicArticles(string? category = null, string? search = null,
        int limit = 100, string kind = "news")
        => PublicArticlesCore(category, search, limit, kind, false);

    public IReadOnlyList<L12ArticleSummaryView> PublicArticleSummaries(string? category = null,
        string? search = null, int limit = 100, string kind = "news")
        => PublicArticlesCore(category, search, limit, kind, true).Select(row =>
            new L12ArticleSummaryView(row.Id, row.Title, row.Summary, row.Body, row.Category,
                row.CoverUrl, row.Link, row.Slug, row.Pinned, row.Status, row.HasUnpublishedChanges,
                row.PublishAt, row.CreatedAt, row.UpdatedAt, row.PublishedAt, row.Author, row.UpdatedBy,
                row.PublishedBy, row.Revision, row.Kind, row.CategoryId, row.MediaAssetId,
                row.SortOrder, row.VideoAuthorName)).ToArray();

    private IReadOnlyList<L12ArticleView> PublicArticlesCore(string? category, string? search,
        int limit, string kind, bool previewOnly)
    {
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            var normalizedKind = NormalizeSiteKind(kind);
            var rows = _data.Articles
                .Where(row => row.Published is not null &&
                    (row.Status == "published" || row.Status == "scheduled" && row.PublishAt <= now))
                .Where(row => row.Published!.Kind == normalizedKind)
                .Where(row => string.IsNullOrWhiteSpace(category) ||
                    string.Equals(row.Published!.Category, category.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(row.Published!.CategoryId, category.Trim(), StringComparison.OrdinalIgnoreCase))
                .Where(row => MatchesArticleSearch(row.Published!, search))
                .OrderByDescending(row => row.Published!.Pinned)
                .ThenByDescending(row => row.Published!.PublishedAt)
                .ThenBy(row => row.Id)
                .Take(Math.Clamp(limit, 1, 200)).ToArray();
            var accountNames = ArticleAccountNamesLocked(rows);
            return rows.Select(row => ToPublicArticleView(row, accountNames, previewOnly)).ToArray();
        }
    }

    public L12ArticleView? PublicArticle(string idOrSlug)
    {
        lock (_gate)
        {
            var key = (idOrSlug ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(key)) return null;
            var now = DateTimeOffset.UtcNow;
            var row = _data.Articles.FirstOrDefault(item => item.Published is not null
                && (item.Status == "published" || item.Status == "scheduled" && item.PublishAt <= now)
                && item.Published.Kind == "news"
                && (string.Equals(item.Id, key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(item.Published.Slug, key, StringComparison.OrdinalIgnoreCase)));
            return row is null ? null : ToPublicArticleView(row);
        }
    }

    public IReadOnlyList<L12ArticleView> AdminArticles(string? status = null, string? category = null,
        string? search = null, int limit = 300, string kind = "news")
    {
        lock (_gate)
        {
            var normalizedKind = NormalizeSiteKind(kind);
            var rows = _data.Articles
                .Where(row => row.Kind == normalizedKind)
                .Where(row => string.IsNullOrWhiteSpace(status) || row.Status == status.Trim())
                .Where(row => string.IsNullOrWhiteSpace(category) || row.Category == category.Trim() ||
                    row.CategoryId == category.Trim())
                .Where(row => MatchesArticleSearch(row, search))
                .OrderByDescending(row => row.Pinned)
                .ThenByDescending(row => row.PublishAt ?? DateTimeOffset.MinValue)
                .ThenBy(row => row.Id)
                .Take(Math.Clamp(limit, 1, 500)).ToArray();
            var accountNames = ArticleAccountNamesLocked(rows);
            return rows.Select(row => ToAdminArticleView(row, accountNames)).ToArray();
        }
    }

    public L12ArticleView? AdminArticle(string id)
    {
        lock (_gate)
        {
            var row = FindArticle(id);
            return row is null ? null : ToAdminArticleView(row);
        }
    }

    public L12ArticleView SaveArticleDraft(L12AccountView actor, L12ArticleDraft draft,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var kind = RequireSiteKind(draft.Kind);
            // Reject an invalid structured body before adding or mutating a live draft row.
            if (kind == "news" && draft.Body is { Length: > 100_000 } && TryParseStructuredArticleBody(draft.Body, out var oversized))
            {
                oversized.Dispose();
                throw new ArgumentException("资讯正文超过 100000 字符，请精简后重试");
            }
            var body = kind == "video" ? string.Empty : Limit(draft.Body, 100_000);
            var row = string.IsNullOrWhiteSpace(draft.Id) ? null : FindArticle(draft.Id);
            if (kind == "news") ValidateStructuredArticleBody(body, publishing: false, actor, row?.Body);
            if (row is null)
            {
                row = new ArticleRow
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Kind = kind,
                    CreatedAt = DateTimeOffset.UtcNow,
                    CreatedByAccountId = actor.Id,
                    VideoAuthorRequired = kind == "video",
                };
                _data.Articles.Add(row);
            }
            else if (draft.ExpectedRevision is not null && row.Revision != draft.ExpectedRevision)
                throw new InvalidOperationException("稿件已被其他操作更新，未覆盖最新内容；当前编辑已保留，可继续编辑后提交");
            else if (row.Kind != kind)
                throw new ArgumentException("稿件建立后不能改变内容类型");

            var category = FindCategory(kind, draft.CategoryId, draft.Category, true)
                ?? throw new ArgumentException("所选分类不存在");
            SiteMediaRow? media = null;
            if (!string.IsNullOrWhiteSpace(draft.MediaAssetId))
            {
                media = ActiveMedia(draft.MediaAssetId) ?? throw new ArgumentException("所选封面素材不存在或已删除");
                if (media.Kind != kind) throw new ArgumentException("封面素材类型与稿件类型不一致");
            }
            else if (!string.IsNullOrWhiteSpace(draft.CoverUrl))
                throw new ArgumentException("封面不能填写图片链接，请通过站点素材上传");

            row.Title = Limit(draft.Title, 180);
            row.Summary = kind == "video" ? string.Empty : Limit(draft.Summary, 600);
            row.Body = body;
            row.VideoAuthorName = kind == "video" ? NormalizeVideoAuthorName(draft.VideoAuthorName) : string.Empty;
            row.Kind = kind;
            row.CategoryId = category.Id;
            row.Category = category.Name;
            row.MediaAssetId = media?.Id;
            row.CoverUrl = media is null ? string.Empty : SiteMediaUrl(media.Id);
            row.Link = NormalizeOptionalUrl(draft.Link, "文章链接", allowRelative: true);
            row.Slug = UniqueArticleSlug(row.Id, draft.Slug);
            row.Pinned = draft.Pinned;
            row.SortOrder = Math.Clamp(draft.SortOrder, 0, 100_000);
            row.PublishAt = draft.PublishAt;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.UpdatedByAccountId = actor.Id;
            row.Revision++;
            row.HasUnpublishedChanges = row.Published is null || !MatchesPublished(row);
            if (row.Status is "withdrawn" or "archived") row.Status = "draft";
            AppendArticleRevision(row, actor.Id, "save-draft");
            AddAdminAudit(actor, "article", "save-draft", row.Id, null, row.Title, null, context);
            Save();
            return ToAdminArticleView(row);
        }
    }

    public L12ArticleView PublishArticle(L12AccountView actor, string id,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var row = FindArticle(id) ?? throw new KeyNotFoundException("稿件不存在");
            if (string.IsNullOrWhiteSpace(row.Title)) throw new ArgumentException("发布前必须填写标题");
            if (row.Kind != "video" && string.IsNullOrWhiteSpace(row.Body))
                throw new ArgumentException("发布前必须填写正文");
            if (row.Kind == "news") ValidateStructuredArticleBody(row.Body, publishing: true);
            if (row.Kind == "video" && string.IsNullOrWhiteSpace(row.Link))
                throw new ArgumentException("视频发布前必须填写播放链接");
            if (row.Kind == "video" && row.VideoAuthorRequired && string.IsNullOrWhiteSpace(row.VideoAuthorName))
                throw new ArgumentException("新视频发布前必须填写作者名");
            var category = FindCategory(row.Kind, row.CategoryId, row.Category, false)
                ?? throw new ArgumentException("发布前必须选择启用的分类");
            row.CategoryId = category.Id;
            row.Category = category.Name;
            if (row.Kind is "video" or "product" && ActiveMedia(row.MediaAssetId) is null)
                throw new ArgumentException(row.Kind == "video" ? "视频发布前必须上传封面" : "商品发布前必须上传商品图");
            var publishAt = row.PublishAt ?? DateTimeOffset.UtcNow;
            row.PublishAt = publishAt;
            row.Published = PublishedSnapshot(row, publishAt, actor.Id);
            row.Status = publishAt > DateTimeOffset.UtcNow ? "scheduled" : "published";
            row.HasUnpublishedChanges = false;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.UpdatedByAccountId = actor.Id;
            row.Revision++;
            AppendArticleRevision(row, actor.Id, row.Status);
            AddAdminAudit(actor, "article", row.Status, row.Id, null, row.Title, null, context);
            Save();
            return ToAdminArticleView(row);
        }
    }

    public L12ArticleView ChangeArticleStatus(L12AccountView actor, string id, string action,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var row = FindArticle(id) ?? throw new KeyNotFoundException("稿件不存在");
            var previous = row.Status;
            row.Status = action switch
            {
                "withdraw" => "withdrawn",
                "archive" => "archived",
                "restore" => "draft",
                _ => throw new ArgumentException("无效的稿件状态操作"),
            };
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.UpdatedByAccountId = actor.Id;
            row.Revision++;
            AppendArticleRevision(row, actor.Id, action);
            AddAdminAudit(actor, "article", action, row.Id, previous, row.Status, null, context);
            Save();
            return ToAdminArticleView(row);
        }
    }

    public IReadOnlyList<L12ArticleRevisionView> ArticleRevisions(string id)
    {
        lock (_gate)
        {
            var row = FindArticle(id) ?? throw new KeyNotFoundException("稿件不存在");
            return row.Revisions.OrderByDescending(item => item.Revision).Select(item => new L12ArticleRevisionView(
                item.Revision, item.Action, item.Title, item.Summary, item.Body, item.Category, item.CoverUrl,
                item.Link, item.Slug, item.Pinned, item.PublishAt, ArticleAccountName(item.ActorAccountId), item.CreatedAt,
                item.Kind, item.CategoryId, item.MediaAssetId, item.SortOrder, item.VideoAuthorName)).ToArray();
        }
    }

    public L12ArticleView RestoreArticleRevision(L12AccountView actor, string id, long revision,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var row = FindArticle(id) ?? throw new KeyNotFoundException("稿件不存在");
            var snapshot = row.Revisions.FirstOrDefault(item => item.Revision == revision)
                ?? throw new KeyNotFoundException("稿件历史版本不存在");
            row.Title = snapshot.Title;
            row.Summary = snapshot.Summary;
            row.Body = snapshot.Body;
            row.Category = snapshot.Category;
            row.CoverUrl = snapshot.CoverUrl;
            row.Link = snapshot.Link;
            row.Slug = UniqueArticleSlug(row.Id, snapshot.Slug);
            row.Pinned = snapshot.Pinned;
            row.PublishAt = snapshot.PublishAt;
            row.Kind = snapshot.Kind;
            row.CategoryId = snapshot.CategoryId;
            row.MediaAssetId = snapshot.MediaAssetId;
            row.SortOrder = snapshot.SortOrder;
            row.VideoAuthorName = snapshot.VideoAuthorName;
            row.CoverUrl = string.IsNullOrWhiteSpace(snapshot.MediaAssetId)
                ? snapshot.CoverUrl : SiteMediaUrl(snapshot.MediaAssetId);
            row.Status = "draft";
            row.HasUnpublishedChanges = true;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.UpdatedByAccountId = actor.Id;
            row.Revision++;
            AppendArticleRevision(row, actor.Id, $"restore:{revision}");
            AddAdminAudit(actor, "article", "restore-revision", row.Id, revision.ToString(), row.Revision.ToString(), null, context);
            Save();
            return ToAdminArticleView(row);
        }
    }

    private ArticleRow? FindArticle(string id) => _data.Articles.FirstOrDefault(item => item.Id == id.Trim());

    private L12ArticleView ToAdminArticleView(ArticleRow row) => ToAdminArticleView(row, null);

    private L12ArticleView ToAdminArticleView(ArticleRow row, IReadOnlyDictionary<string, string>? accountNames)
        => new(row.Id, row.Title, row.Summary, row.Body,
        row.Category, string.IsNullOrWhiteSpace(row.MediaAssetId) ? row.CoverUrl : SiteMediaUrl(row.MediaAssetId),
        row.Link, row.Slug, row.Pinned, row.Status, row.HasUnpublishedChanges,
        row.PublishAt, row.CreatedAt, row.UpdatedAt, row.Published?.PublishedAt,
        ArticleAccountName(row.CreatedByAccountId, accountNames),
        ArticleAccountName(row.UpdatedByAccountId, accountNames),
        row.Published is null ? null : ArticleAccountName(row.Published.PublishedByAccountId, accountNames),
        row.Revision, row.Kind, row.CategoryId, row.MediaAssetId, row.SortOrder,
        ArticleBodyMedia(row.Body), row.VideoAuthorName);

    private L12ArticleView ToPublicArticleView(ArticleRow row) => ToPublicArticleView(row, null);

    private L12ArticleView ToPublicArticleView(ArticleRow row, IReadOnlyDictionary<string, string>? accountNames,
        bool previewOnly = false)
    {
        var value = row.Published!;
        var coverUrl = string.IsNullOrWhiteSpace(value.MediaAssetId) ? value.CoverUrl : SiteMediaUrl(value.MediaAssetId);
        return new L12ArticleView(row.Id, value.Title, value.Summary,
            previewOnly ? (string.IsNullOrWhiteSpace(value.Summary) ? ArticleBodyPreview(value.Body) : "") : value.Body,
            value.Category, coverUrl,
            value.Link, value.Slug, value.Pinned, "published", false, value.PublishedAt, row.CreatedAt,
            value.PublishedAt, value.PublishedAt, ArticleAccountName(row.CreatedByAccountId, accountNames),
            ArticleAccountName(value.PublishedByAccountId, accountNames),
            ArticleAccountName(value.PublishedByAccountId, accountNames), row.Revision, value.Kind, value.CategoryId,
            value.MediaAssetId, value.SortOrder, previewOnly ? null : ArticleBodyMedia(value.Body), value.VideoAuthorName);
    }

    private static string ArticleBodyPreview(string body)
    {
        var text = body;
        var structured = false;
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("format", out var format)
                && format.ValueKind == JsonValueKind.String && format.GetString() == "l12-blocks"
                && document.RootElement.TryGetProperty("blocks", out var blocks) && blocks.ValueKind == JsonValueKind.Array)
            {
                structured = true;
                text = string.Join(' ', blocks.EnumerateArray().Select(block =>
                {
                    if (block.ValueKind != JsonValueKind.Object || !block.TryGetProperty("type", out var type)
                        || type.ValueKind != JsonValueKind.String) return "";
                    if (type.GetString() is "seasonDisasters" or "seasonRestrictions")
                        return JsonString(block, "seasonName") + (type.GetString() == "seasonDisasters" ? " · 赛季天灾" : " · 赛季禁限");
                    var key = type.GetString() is "image" or "card" ? "caption" : "text";
                    return block.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "";
                }));
            }
        }
        catch (JsonException) { }
        var plain = structured ? string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            : L12SharePage.PlainText(text);
        return plain.Length > 260 ? plain[..260].TrimEnd() + "…" : plain;
    }

    private IReadOnlyDictionary<string, string> ArticleAccountNamesLocked(IEnumerable<ArticleRow> rows)
    {
        var accountIds = rows.SelectMany(row => new[]
            {
                row.CreatedByAccountId,
                row.UpdatedByAccountId,
                row.Published?.PublishedByAccountId ?? string.Empty,
            })
            .Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        return _data.Accounts.Where(item => accountIds.Contains(item.Id))
            .ToDictionary(item => item.Id, PublicUsername, StringComparer.Ordinal);
    }

    private string ArticleAccountName(string accountId, IReadOnlyDictionary<string, string>? accountNames = null)
    {
        if (string.IsNullOrWhiteSpace(accountId)) return "系统迁移";
        if (accountNames is not null)
            return accountNames.TryGetValue(accountId, out var name) ? name : "已注销管理员";
        return _data.Accounts.FirstOrDefault(item => item.Id == accountId) is { } account
            ? PublicUsername(account) : "已注销管理员";
    }

    private void AppendArticleRevision(ArticleRow row, string actorId, string action)
    {
        row.Revisions.Add(new ArticleRevisionRow
        {
            Revision = row.Revision,
            Action = action,
            Title = row.Title,
            Summary = row.Summary,
            Body = row.Body,
            Category = row.Category,
            CoverUrl = row.CoverUrl,
            Link = row.Link,
            Slug = row.Slug,
            Pinned = row.Pinned,
            PublishAt = row.PublishAt,
            Kind = row.Kind,
            CategoryId = row.CategoryId,
            MediaAssetId = row.MediaAssetId,
            SortOrder = row.SortOrder,
            VideoAuthorName = row.VideoAuthorName,
            ActorAccountId = actorId,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        if (row.Revisions.Count > 50)
            row.Revisions = row.Revisions.OrderByDescending(item => item.Revision).Take(50).OrderBy(item => item.Revision).ToList();
    }

    private static ArticlePublishedRow PublishedSnapshot(ArticleRow row, DateTimeOffset publishedAt, string actorId) => new()
    {
        Title = row.Title,
        Summary = row.Summary,
        Body = row.Body,
        Category = row.Category,
        CoverUrl = row.CoverUrl,
        Link = row.Link,
        Slug = row.Slug,
        Pinned = row.Pinned,
        PublishedAt = publishedAt,
        PublishedByAccountId = actorId,
        Kind = row.Kind,
        CategoryId = row.CategoryId,
        MediaAssetId = row.MediaAssetId,
        SortOrder = row.SortOrder,
        VideoAuthorName = row.VideoAuthorName,
    };

    private static bool MatchesPublished(ArticleRow row) => row.Published is { } value
        && row.Title == value.Title && row.Summary == value.Summary && row.Body == value.Body
        && row.Category == value.Category && row.CoverUrl == value.CoverUrl && row.Link == value.Link
        && row.Slug == value.Slug && row.Pinned == value.Pinned && row.PublishAt == value.PublishedAt
        && row.Kind == value.Kind && row.CategoryId == value.CategoryId && row.MediaAssetId == value.MediaAssetId
        && row.SortOrder == value.SortOrder && row.VideoAuthorName == value.VideoAuthorName;

    private static bool MatchesArticleSearch(ArticleRow row, string? search)
        => string.IsNullOrWhiteSpace(search) || new[] { row.Title, row.Summary, row.Body, row.Category, row.Slug, row.VideoAuthorName }
            .Any(value => value.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool MatchesArticleSearch(ArticlePublishedRow row, string? search)
        => string.IsNullOrWhiteSpace(search) || new[] { row.Title, row.Summary, row.Body, row.Category, row.Slug, row.VideoAuthorName }
            .Any(value => value.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string NormalizeVideoAuthorName(string? value)
    {
        var normalized = (value ?? string.Empty).Trim();
        if (normalized.Length > 80) throw new ArgumentException("视频作者名不能超过 80 个字符");
        if (normalized.Any(char.IsControl)) throw new ArgumentException("视频作者名不能包含换行或控制字符");
        return normalized;
    }

    private IReadOnlyList<L12SiteMediaEmbedView> ArticleBodyMedia(string? body)
        => ArticleBodyMediaIds(body).Select(ActiveMedia).Where(row => row is not null)
            .Select(row => ToSiteMediaEmbedView(row!)).ToArray();

    private static IReadOnlyList<string> ArticleBodyMediaIds(string? body)
    {
        if (!TryParseStructuredArticleBody(body, out var document)) return [];
        using (document)
        {
            if (!document.RootElement.TryGetProperty("blocks", out var blocks) ||
                blocks.ValueKind != JsonValueKind.Array) return [];
            return blocks.EnumerateArray()
                .Where(block => JsonString(block, "type") == "image")
                .Select(block => JsonString(block, "mediaAssetId"))
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }
    }

    private static Dictionary<string, JsonElement> SavedSeasonBlocks(string? body)
    {
        var saved = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (!TryParseStructuredArticleBody(body, out var document)) return saved;
        using (document)
        {
            if (document.RootElement.TryGetProperty("blocks", out var blocks) && blocks.ValueKind == JsonValueKind.Array)
                foreach (var block in blocks.EnumerateArray())
                    if (block.ValueKind == JsonValueKind.Object && JsonString(block, "type") is "seasonDisasters" or "seasonRestrictions")
                        saved[JsonString(block, "id")] = block.Clone();
        }
        return saved;
    }

    private void ValidateSeasonArticleBlock(JsonElement block, bool publishing, L12AccountView? actor,
        IReadOnlyDictionary<string, JsonElement> saved)
    {
        var type = JsonString(block, "type");
        var id = JsonString(block, "id");
        var sourceSlot = JsonString(block, "sourceSlot");
        var field = type == "seasonDisasters" ? "disasterCardIds" : "cardRestrictions";
        RequireOnlyProperties(block, "id", "type", "seasonId", "seasonName", "revision", "sourceSlot", field);
        if (sourceSlot is not ("current" or "next")
            || !block.TryGetProperty(field, out var values) || values.ValueKind != JsonValueKind.Array)
            throw new ArgumentException("赛季组件来源或内容无效");
        if (type == "seasonRestrictions")
            foreach (var entry in values.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) throw new ArgumentException("赛季禁限条目必须是对象");
                RequireOnlyProperties(entry, "cardId", "maxCopies", "masterId", "excludedMasterIds");
            }

        // Saved blocks stay pinned even after rollover, deletion or revision of their source.
        if (publishing || saved.TryGetValue(id, out var previous) && JsonElement.DeepEquals(previous, block)) return;
        if (actor is null || !L12Authorization.HasPermission(actor, L12Permission.AdminOperationsRead))
            throw new ArgumentException("新增或更新赛季组件需要运营配置读取权限");
        var season = _data.SeasonDefinitions.SingleOrDefault(item =>
            item.LifecycleStatus == (sourceSlot == "next" ? "draft" : "active"));
        if (season is null) throw new ArgumentException("所选赛季已不存在，请重新选择或移除组件");
        // Compare only the exact public projection. Never serialize the whole draft or its private reasons.
        var expected = new Dictionary<string, object>
        {
            ["id"] = id, ["type"] = type, ["sourceSlot"] = sourceSlot,
            ["seasonId"] = season.SeasonId, ["seasonName"] = season.Name, ["revision"] = season.Revision,
            [field] = type == "seasonDisasters"
                ? season.Configuration.DisasterPool.CardIds
                : season.Configuration.CardRestrictions.Select(rule => new L12PublicTournamentCardRestrictionView(
                    rule.CardId, rule.MaxCopies, rule.MasterId, rule.ExcludedMasterIds)),
        };
        if (!JsonElement.DeepEquals(block, JsonSerializer.SerializeToElement(expected, ArticleSeasonJson)))
            throw new ArgumentException("赛季组件与已保存的赛季版本不一致，请更新组件后重试");
    }

    private static readonly JsonSerializerOptions ArticleSeasonJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private void ValidateStructuredArticleBody(string? body, bool publishing,
        L12AccountView? actor = null, string? previousBody = null)
    {
        if (!TryParseStructuredArticleBody(body, out var document)) return;
        using (document)
        {
            var root = document.RootElement;
            RequireOnlyProperties(root, "format", "version", "blocks");
            if (!root.TryGetProperty("version", out var version) || !version.TryGetInt32(out var schema) || schema != 1)
                throw new ArgumentException("结构化正文版本必须为 1");
            if (!root.TryGetProperty("blocks", out var blocks) || blocks.ValueKind != JsonValueKind.Array ||
                blocks.GetArrayLength() > 200)
                throw new ArgumentException("结构化正文必须包含不超过 200 个内容块");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var hasContent = false;
            IReadOnlyDictionary<string, L12AlternateArtView>? articleArts = null;
            Dictionary<string, JsonElement>? savedSeasons = null;
            foreach (var block in blocks.EnumerateArray())
            {
                if (block.ValueKind != JsonValueKind.Object) throw new ArgumentException("正文内容块必须是对象");
                var id = JsonString(block, "id");
                if (string.IsNullOrWhiteSpace(id))
                    throw new ArgumentException("正文内容块缺少标识或标识为空");
                if (id.Length > 80)
                    throw new ArgumentException("正文内容块标识不能超过 80 个字符");
                if (!ids.Add(id))
                    throw new ArgumentException($"正文内容块标识不能重复：{id}");
                var type = JsonString(block, "type");
                if (type == "image")
                {
                    RequireOnlyProperties(block, "id", "type", "mediaAssetId", "alt", "caption");
                    var mediaId = JsonString(block, "mediaAssetId");
                    var alt = JsonString(block, "alt");
                    var caption = JsonString(block, "caption");
                    if (alt.Length > 180 || caption.Length > 500 || HasUnsafeControlCharacters(alt) ||
                        HasUnsafeControlCharacters(caption))
                        throw new ArgumentException("正文图片替代文字或说明超过限制或包含控制字符");
                    var media = ActiveMedia(mediaId);
                    if (!string.IsNullOrWhiteSpace(mediaId) && (media is null || media.Kind != "article"))
                        throw new ArgumentException("正文图片必须引用已上传的资讯正文素材");
                    if (publishing && (media is null || string.IsNullOrWhiteSpace(alt)))
                        throw new ArgumentException("发布前每个正文图片块都必须上传图片并填写替代文字");
                    hasContent |= media is not null;
                    continue;
                }

                if (type == "divider")
                {
                    RequireOnlyProperties(block, "id", "type");
                    continue;
                }

                if (type == "card")
                {
                    RequireOnlyProperties(block, "id", "type", "cardId", "caption", "alternateArtId");
                    var cardId = JsonString(block, "cardId");
                    ValidateJsonString(block, "caption", 500);
                    var caption = JsonString(block, "caption");
                    var canonicalCardId = cardId.Trim().ToUpperInvariant();
                    if (cardId != canonicalCardId || cardId.Length is 0 or > 100 || HasUnsafeControlCharacters(cardId)
                        || _officialCards.Count == 0 || !_officialCards.ContainsKey(cardId))
                        throw new ArgumentException($"正文单卡必须引用权威卡池中的规范卡号：{cardId}");
                    if (HasUnsafeControlCharacters(caption))
                        throw new ArgumentException("正文单卡备注超过限制或包含控制字符");
                    if (block.TryGetProperty("alternateArtId", out _))
                    {
                        ValidateJsonString(block, "alternateArtId", 100);
                        var alternateArtId = JsonString(block, "alternateArtId");
                        if (string.IsNullOrWhiteSpace(alternateArtId) || alternateArtId != alternateArtId.Trim()
                            || HasUnsafeControlCharacters(alternateArtId))
                            throw new ArgumentException("正文单卡异画标识无效");
                        articleArts ??= AlternateArtDefinitionsLocked(false, false, requireAvailable: true)
                            .Where(art => art.Active && art.Kind == "alternate-art")
                            .ToDictionary(art => art.Id, StringComparer.Ordinal);
                        if (!articleArts.TryGetValue(alternateArtId, out var art) || art.BaseCardId != cardId)
                            throw new ArgumentException("正文单卡异画必须引用公开且启用的同一基础卡版本");
                    }
                    hasContent = true;
                    continue;
                }

                if (type is "seasonDisasters" or "seasonRestrictions")
                {
                    ValidateSeasonArticleBlock(block, publishing, actor, savedSeasons ??= SavedSeasonBlocks(previousBody));
                    hasContent = true;
                    continue;
                }
                if (type == "publicDeck")
                {
                    RequireOnlyProperties(block, "id", "type", "reference");
                    var reference = JsonString(block, "reference");
                    if (reference.Length != PublicDeckCodeLength || reference.Any(character => !PublicDeckCodeAlphabet.Contains(character))
                        || FindPublishedDeck(reference) is null)
                        throw new ArgumentException("正文公共牌库必须引用已公开牌库的规范短码");
                    hasContent = true;
                    continue;
                }

                if (type is not ("paragraph" or "h2" or "h3" or "bulletList" or "orderedList" or "quote"))
                    throw new ArgumentException($"正文内容块类型不在白名单中：{type}");
                RequireOnlyProperties(block, "id", "type", "text", "marks", "align");
                var text = JsonString(block, "text");
                if (text.Length > 20_000 || HasUnsafeControlCharacters(text))
                    throw new ArgumentException("正文文本块超过 20000 字或包含非法控制字符");
                hasContent |= !string.IsNullOrWhiteSpace(text);
                var align = JsonString(block, "align");
                if (!string.IsNullOrWhiteSpace(align) && align is not ("left" or "center" or "right" or "justify"))
                    throw new ArgumentException($"正文对齐方式不在白名单中：{align}");
                if (!block.TryGetProperty("marks", out var marks)) continue;
                if (marks.ValueKind != JsonValueKind.Array || marks.GetArrayLength() > 200)
                    throw new ArgumentException("单个正文块的格式标记不能超过 200 个");
                foreach (var mark in marks.EnumerateArray())
                {
                    if (mark.ValueKind != JsonValueKind.Object) throw new ArgumentException("正文格式标记必须是对象");
                    RequireOnlyProperties(mark, "type", "from", "to", "href");
                    var markType = JsonString(mark, "type");
                    if (markType is not ("bold" or "italic" or "underline" or "strikethrough" or "link"))
                        throw new ArgumentException($"正文格式标记不在白名单中：{markType}");
                    if (!mark.TryGetProperty("from", out var fromValue) || !fromValue.TryGetInt32(out var from) ||
                        !mark.TryGetProperty("to", out var toValue) || !toValue.TryGetInt32(out var to) ||
                        from < 0 || to <= from || to > text.Length)
                        throw new ArgumentException("正文格式标记范围无效");
                    var href = JsonString(mark, "href");
                    if (markType == "link")
                    {
                        if (string.IsNullOrWhiteSpace(href)) throw new ArgumentException("链接标记必须填写地址");
                        _ = NormalizeOptionalUrl(href, "正文链接", allowRelative: true);
                    }
                    else if (!string.IsNullOrWhiteSpace(href))
                        throw new ArgumentException("只有链接标记可以包含地址");
                }
            }
            if (publishing && !hasContent) throw new ArgumentException("发布前正文至少需要一个非空内容块");
        }
    }

    private static bool TryParseStructuredArticleBody(string? body, out JsonDocument document)
    {
        document = null!;
        if (string.IsNullOrWhiteSpace(body) || !body.TrimStart().StartsWith('{')) return false;
        JsonDocument parsed;
        try { parsed = JsonDocument.Parse(body); }
        catch (JsonException) { return false; }
        if (parsed.RootElement.ValueKind != JsonValueKind.Object ||
            JsonString(parsed.RootElement, "format") != "l12-blocks")
        {
            parsed.Dispose();
            return false;
        }
        document = parsed;
        return true;
    }

    private static void RequireOnlyProperties(JsonElement element, params string[] allowed)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
            if (!seen.Add(property.Name) || !allowed.Contains(property.Name, StringComparer.Ordinal))
                throw new ArgumentException($"结构化正文包含未允许字段：{property.Name}");
    }

    private static bool HasUnsafeControlCharacters(string value)
        => value.Any(character => char.IsControl(character) && character is not ('\r' or '\n' or '\t'));

    private string UniqueArticleSlug(string articleId, string slug)
    {
        var normalized = new string((slug ?? string.Empty).Trim().ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) || character == '-' ? character : '-')
            .ToArray()).Trim('-');
        while (normalized.Contains("--", StringComparison.Ordinal)) normalized = normalized.Replace("--", "-", StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(normalized)) normalized = $"article-{articleId[..Math.Min(12, articleId.Length)]}";
        normalized = Limit(normalized, 100);
        if (_data.Articles.Any(item => item.Id != articleId && string.Equals(item.Slug, normalized, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("文章链接标识已被使用");
        return normalized;
    }

    private static string NormalizeLegacyArticleCategory(string? category)
        => string.IsNullOrWhiteSpace(category) ? "官方公告" : Limit(category, 40);

    private static string NormalizeOptionalUrl(string? value, string label, bool allowRelative = false)
    {
        var normalized = Limit(value, 2000);
        if (string.IsNullOrWhiteSpace(normalized)) return string.Empty;
        if (allowRelative && normalized.StartsWith('/') && !normalized.StartsWith("//", StringComparison.Ordinal)) return normalized;
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new ArgumentException($"{label}必须是 http(s) 地址{(allowRelative ? "或站内路径" : string.Empty)}");
        return normalized;
    }

    private static string Limit(string? value, int length)
    {
        var normalized = value?.Trim() ?? string.Empty;
        return normalized[..Math.Min(normalized.Length, length)];
    }

    private static string LegacyString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
    private static bool LegacyBool(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind is JsonValueKind.True;
    private static DateTimeOffset? LegacyDate(JsonElement element, string property)
        => DateTimeOffset.TryParse(LegacyString(element, property), out var value) ? value : null;

    private static void NormalizeArticle(ArticleRow row)
    {
        row.Id = string.IsNullOrWhiteSpace(row.Id) ? Guid.NewGuid().ToString("N") : row.Id;
        row.Title ??= string.Empty;
        row.Summary ??= string.Empty;
        row.Body ??= string.Empty;
        row.Kind = NormalizeSiteKind(row.Kind);
        row.Category = NormalizeLegacyArticleCategory(row.Category);
        row.CoverUrl ??= string.Empty;
        row.MediaAssetId = string.IsNullOrWhiteSpace(row.MediaAssetId) ? null : row.MediaAssetId.Trim();
        row.CategoryId = string.IsNullOrWhiteSpace(row.CategoryId) ? null : row.CategoryId.Trim();
        row.Link ??= string.Empty;
        row.Slug = string.IsNullOrWhiteSpace(row.Slug) ? $"article-{row.Id[..Math.Min(12, row.Id.Length)]}" : row.Slug;
        row.Status = row.Status is "draft" or "published" or "scheduled" or "withdrawn" or "archived" ? row.Status : "draft";
        row.ImportProvider = NormalizeImportMetadata(row.ImportProvider, 32);
        row.ImportProjectId = NormalizeImportMetadata(row.ImportProjectId, 32);
        row.ImportItemId = NormalizeImportMetadata(row.ImportItemId, 32);
        row.ImportSourceFingerprint = NormalizeImportMetadata(row.ImportSourceFingerprint, 64);
        row.ImportProjectionFingerprint = NormalizeImportMetadata(row.ImportProjectionFingerprint, 64);
        row.Revisions ??= [];
        foreach (var revision in row.Revisions)
        {
            revision.Kind = NormalizeSiteKind(revision.Kind);
            revision.Category = NormalizeLegacyArticleCategory(revision.Category);
            revision.CoverUrl ??= string.Empty;
            revision.MediaAssetId = string.IsNullOrWhiteSpace(revision.MediaAssetId) ? null : revision.MediaAssetId.Trim();
            revision.CategoryId = string.IsNullOrWhiteSpace(revision.CategoryId) ? null : revision.CategoryId.Trim();
        }
        if (row.Published is { } published)
        {
            published.Kind = NormalizeSiteKind(published.Kind);
            published.Category = NormalizeLegacyArticleCategory(published.Category);
            published.CoverUrl ??= string.Empty;
            published.MediaAssetId = string.IsNullOrWhiteSpace(published.MediaAssetId) ? null : published.MediaAssetId.Trim();
            published.CategoryId = string.IsNullOrWhiteSpace(published.CategoryId) ? null : published.CategoryId.Trim();
        }
        if (row.CreatedAt == default) row.CreatedAt = DateTimeOffset.UtcNow;
        if (row.UpdatedAt == default) row.UpdatedAt = row.CreatedAt;
    }

    private static string? NormalizeImportMetadata(string? value, int maxLength)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized[..Math.Min(normalized.Length, maxLength)];
    }
}
