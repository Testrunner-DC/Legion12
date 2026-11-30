namespace TwelveLegions.Server;

// Display-only information for independent gallery cards; never a rules/catalog identity.
public sealed record L12GalleryCardInformation(string? CardType = null, string? Faction = null,
    int? Cost = null, int? Troops = null, int? Hp = null, int? DisasterLevel = null,
    int? TrialValue = null, string? Profession = null, IReadOnlyList<string>? Traits = null,
    int? DeckLimit = null, bool? IsCounterTactic = null);

public sealed record L12AlternateArtView(string Id, string ArtCode, string BaseCardId, string DisplayName, string MediaAssetId,
    string ImageUrl, string ThumbnailUrl, bool Active, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string ProductId = "", string ProductName = "", string CardImageId = "", bool BuiltIn = false,
    string BaseCardName = "", DateTimeOffset? GrantedAt = null, string GrantReason = "",
    IReadOnlyList<L12AlternateArtProductView>? Products = null,
    IReadOnlyList<L12AlternateArtRarityView>? Rarities = null, string Kind = "alternate-art",
    string Effect = "", string Artist = "", string Collaboration = "",
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    L12GalleryCardInformation? CardInformation = null);
public sealed record L12AlternateArtSearchPage(IReadOnlyList<L12AlternateArtView> Items, int Total, int Page, int PageSize);
public sealed record L12AlternateArtGrantNotificationView(string Id, string AlternateArtId, string DisplayName,
    string ArtCode, string BaseCardId, string BaseCardName, string Reason, DateTimeOffset GrantedAt,
    string ImageUrl, string ThumbnailUrl, string CardImageId, bool BuiltIn);
public sealed record L12AlternateArtProductView(string Id, string Name, bool Active,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string CategoryId = "", string CategoryName = "",
    string Source = "legacy", string Status = "active", bool ShowInGalleryFilter = true, int ReleaseOrder = 0);
public sealed record L12AlternateArtRarityView(string Id, string Code, string Name, bool Active,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record L12AlternateArtGrantView(string Id, string AccountId, string Username, string AlternateArtId,
    string SourceKind, string SourceReference, DateTimeOffset GrantedAt, DateTimeOffset? RevokedAt);
public sealed record L12AlternateArtGrantSearchPage(IReadOnlyList<L12AlternateArtGrantView> Items, int Total,
    int Page, int PageSize);
public sealed record L12AlternateArtDraft(string? Id, string ArtCode, string BaseCardId, string DisplayName, string MediaAssetId,
    bool Active = true, string ProductId = "", string Kind = "alternate-art", string Effect = "",
    L12GalleryCardInformation? CardInformation = null);
public sealed record L12AlternateArtProductDraft(string? Id, string Name, bool Active = true);
public sealed record L12AlternateArtProductMergeDraft(string TargetProductId, IReadOnlyList<string> SourceProductIds);
public sealed record L12AlternateArtProductMergeResult(L12AlternateArtProductView Target,
    IReadOnlyList<L12AlternateArtProductView> Sources, int MigratedMetadataRows,
    int ArchivedSiteProducts, int DisabledLegacyProducts);
public sealed record L12AlternateArtRarityDraft(string? Id, string Code, string Name, bool Active = true);
public sealed record L12AlternateArtMetadataDraft(string AlternateArtId, IReadOnlyList<string> ProductIds,
    IReadOnlyList<string> RarityIds, string? Artist = null, string? Collaboration = null);
public sealed record L12AlternateArtImageDraft(string AlternateArtId, string MediaAssetId);
public sealed record L12AlternateArtGrantDraft(string AlternateArtId, string AccountId, string SourceKind,
    string SourceReference = "");
public sealed record L12AlternateArtAwardRuleView(string Id, string AlternateArtId, string Kind, string SeasonId,
    string EventId, int MinimumTierIndex, bool Active, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    string MasterId = "");
public sealed record L12AlternateArtAwardRuleDraft(string? Id, string AlternateArtId, string Kind, string SeasonId,
    string EventId, int MinimumTierIndex, bool Active = true, string MasterId = "");
public sealed record L12AlternateArtEventDispatchDraft(string RuleId, IReadOnlyList<string> AccountIds);
public sealed record L12AlternateArtRankedParticipantDispatchDraft(string AlternateArtId, string SeasonId = "");
public sealed record L12AlternateArtRankedParticipantDispatchPreview(int EligibleAccounts, int AlreadyGranted,
    int ToGrant, string SourceReference, string SeasonId);

public sealed partial class L12PlatformStore
{
    private static readonly IReadOnlySet<string> AlternateArtGrantSources =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "manual", "rank-reached", "season-final", "master-champion-season-final", "event", "ranked-participants" };
    private static readonly IReadOnlySet<string> AlternateArtAwardKinds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "rank-reached", "season-final", "master-champion-season-final", "event" };

    public IReadOnlyList<L12AlternateArtProductView> AlternateArtProducts(bool includeInactive = false)
    {
        lock (_gate)
        {
            if (_sharedGallery is not null)
                return _sharedGallery.RequireCurrent().Arts.SelectMany(row => row.Products ?? [])
                    .Where(row => includeInactive || row.Active).DistinctBy(row => row.Id)
                    .OrderBy(row => row.ReleaseOrder).ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            return AllAlternateArtProductsLocked().Where(row => includeInactive || row.Active)
            .Select(WithGalleryFilterPreferenceLocked)
            .OrderBy(row => row.ReleaseOrder).ThenBy(row => row.CategoryName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public L12AlternateArtProductView SaveAlternateArtProduct(L12AccountView actor, L12AlternateArtProductDraft draft,
        L12AdminAuditContext? context = null)
    {
        RequireLocalGalleryDefinitions();
        lock (_gate)
        {
            var name = LimitSiteText(draft.Name, 100);
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("异画归属产品名称不能为空");
            var sourceId = draft.Id?.Trim() ?? string.Empty;
            if (sourceId.StartsWith("catalog:", StringComparison.Ordinal) || sourceId.StartsWith("site:", StringComparison.Ordinal))
            {
                var id = ResolveMergedProductIdLocked(sourceId);
                var product = AllAlternateArtProductsLocked().FirstOrDefault(item => item.Id == id)
                    ?? throw new ArgumentException("收录产品不存在");
                var before = System.Text.Json.JsonSerializer.Serialize(product);
                var preference = _data.AlternateArtProductPreferences.FirstOrDefault(item => item.ProductId == id);
                if (preference is null)
                {
                    preference = new AlternateArtProductPreferenceRow { ProductId = id };
                    _data.AlternateArtProductPreferences.Add(preference);
                }
                // Only the gallery's label/availability changes; published product articles retain their approval boundary.
                preference.DisplayName = name;
                preference.ActiveOverride = draft.Active;
                preference.UpdatedByAccountId = actor.Id;
                preference.UpdatedAt = DateTimeOffset.UtcNow;
                var after = WithGalleryFilterPreferenceLocked(product);
                AddAdminAudit(actor, "alternate-art-product", "update", id, before,
                    System.Text.Json.JsonSerializer.Serialize(after), null, context);
                Save();
                return after;
            }
            var requestedId = RemoveProductSourcePrefix(draft.Id, "legacy:");
            var row = string.IsNullOrWhiteSpace(requestedId) ? null : _data.AlternateArtProducts.FirstOrDefault(item => item.Id == requestedId);
            if (!string.IsNullOrWhiteSpace(requestedId) && row is null) throw new ArgumentException("收录产品不存在");
            if (row is null && _data.AlternateArtProducts.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("同名异画归属产品已存在");
            var previous = row is null ? null : System.Text.Json.JsonSerializer.Serialize(ToAlternateArtProductView(row));
            if (row is null) { row = new AlternateArtProductRow { CreatedByAccountId = actor.Id }; _data.AlternateArtProducts.Add(row); }
            row.Name = name;
            row.Active = draft.Active;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            var view = WithGalleryFilterPreferenceLocked(ToAlternateArtProductView(row));
            AddAdminAudit(actor, "alternate-art-product", previous is null ? "create" : "update", row.Id, previous,
                System.Text.Json.JsonSerializer.Serialize(view), null, context);
            Save();
            return view;
        }
    }

    public L12AlternateArtProductMergeResult MergeAlternateArtProducts(L12AccountView actor,
        L12AlternateArtProductMergeDraft draft, L12AdminAuditContext? context = null)
    {
        RequireLocalGalleryDefinitions();
        lock (_gate)
        {
            var all = RawAlternateArtProductsLocked().Select(WithGalleryFilterPreferenceLocked)
                .ToDictionary(item => item.Id, StringComparer.Ordinal);
            var targetId = draft.TargetProductId?.Trim() ?? string.Empty;
            if (!all.TryGetValue(targetId, out var target) || !target.Active)
                throw new ArgumentException("合并目标产品不存在或已停用");
            if (_data.AlternateArtProductMerges.Any(item => item.SourceProductId == targetId))
                throw new ArgumentException("合并目标已经归入其他产品，请选择最终保留的产品");

            var sourceIds = NormalizeIds(draft.SourceProductIds).Where(id => id != targetId).ToArray();
            if (sourceIds.Length == 0) throw new ArgumentException("至少选择一个需要合并的来源产品");
            var sources = new List<L12AlternateArtProductView>();
            foreach (var sourceId in sourceIds)
            {
                if (!all.TryGetValue(sourceId, out var source)) throw new ArgumentException($"来源产品不存在：{sourceId}");
                var existing = _data.AlternateArtProductMerges.FirstOrDefault(item => item.SourceProductId == sourceId);
                if (existing is not null && existing.TargetProductId != targetId)
                    throw new ArgumentException($"来源产品已归入其他产品：{source.Name}");
                sources.Add(source);
            }

            var now = DateTimeOffset.UtcNow;
            foreach (var sourceId in sourceIds)
            {
                var row = _data.AlternateArtProductMerges.FirstOrDefault(item => item.SourceProductId == sourceId);
                if (row is null)
                {
                    row = new AlternateArtProductMergeRow
                    {
                        SourceProductId = sourceId,
                        TargetProductId = targetId,
                        CreatedByAccountId = actor.Id,
                        CreatedAt = now,
                    };
                    _data.AlternateArtProductMerges.Add(row);
                }
                row.TargetProductId = targetId;
                row.UpdatedAt = now;
            }

            var migrated = 0;
            foreach (var metadata in _data.AlternateArtMetadata)
            {
                var next = metadata.ProductIds.Select(ResolveMergedProductIdLocked)
                    .Distinct(StringComparer.Ordinal).ToList();
                if (metadata.ProductIds.SequenceEqual(next, StringComparer.Ordinal)) continue;
                metadata.ProductIds = next;
                metadata.UpdatedByAccountId = actor.Id;
                metadata.UpdatedAt = now;
                migrated++;
            }

            var disabledLegacyProducts = 0;
            foreach (var sourceId in sourceIds)
            {
                if (sourceId.StartsWith("legacy:", StringComparison.Ordinal))
                {
                    var legacyId = RemoveProductSourcePrefix(sourceId, "legacy:");
                    var legacy = _data.AlternateArtProducts.FirstOrDefault(row => row.Id == legacyId);
                    if (legacy is not null && legacy.Active)
                    {
                        legacy.Active = false;
                        legacy.UpdatedAt = now;
                        disabledLegacyProducts++;
                    }
                }
            }

            var result = new L12AlternateArtProductMergeResult(target, sources, migrated,
                0, disabledLegacyProducts);
            AddAdminAudit(actor, "alternate-art-product", "merge", targetId,
                System.Text.Json.JsonSerializer.Serialize(sources.Select(item => item.Id)),
                System.Text.Json.JsonSerializer.Serialize(result), null, context);
            Save();
            return result;
        }
    }

    public IReadOnlyList<L12AlternateArtView> AlternateArts(bool includeInactive = false)
    {
        lock (_gate) return OrderGalleryArts(AlternateArtDefinitionsLocked(false, includeInactive, requireAvailable: true)).ToArray();
    }

    public IReadOnlyList<L12AlternateArtView> AdminAlternateArts(bool includeInactive = true)
    {
        lock (_gate) return OrderGalleryArts(AlternateArtDefinitionsLocked(true, includeInactive, requireAvailable: true)).ToArray();
    }

    public IReadOnlyList<L12AlternateArtRarityView> AlternateArtRarities(bool includeInactive = false)
    {
        lock (_gate)
        {
            if (_sharedGallery is not null)
                return _sharedGallery.RequireCurrent().Arts.SelectMany(row => row.Rarities ?? [])
                    .Where(row => includeInactive || row.Active).DistinctBy(row => row.Id)
                    .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase).ToArray();
            return _data.AlternateArtRarities.Where(row => includeInactive || row.Active)
            .OrderBy(row => row.Code, StringComparer.OrdinalIgnoreCase).Select(ToAlternateArtRarityView).ToArray();
        }
    }

    public L12AlternateArtRarityView SaveAlternateArtRarity(L12AccountView actor, L12AlternateArtRarityDraft draft,
        L12AdminAuditContext? context = null)
    {
        RequireLocalGalleryDefinitions();
        lock (_gate)
        {
            var code = LimitSiteText(draft.Code, 40).ToUpperInvariant();
            var name = LimitSiteText(draft.Name, 80);
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("罕贵编号和名称不能为空");
            var row = string.IsNullOrWhiteSpace(draft.Id) ? null
                : _data.AlternateArtRarities.FirstOrDefault(item => item.Id == draft.Id);
            if (_data.AlternateArtRarities.Any(item => item.Id != row?.Id &&
                item.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("罕贵编号已存在");
            var previous = row is null ? null : System.Text.Json.JsonSerializer.Serialize(ToAlternateArtRarityView(row));
            if (row is null)
            {
                row = new AlternateArtRarityRow { CreatedByAccountId = actor.Id };
                _data.AlternateArtRarities.Add(row);
            }
            row.Code = code;
            row.Name = name;
            row.Active = draft.Active;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            var view = ToAlternateArtRarityView(row);
            AddAdminAudit(actor, "alternate-art-rarity", previous is null ? "create" : "update", row.Id,
                previous, System.Text.Json.JsonSerializer.Serialize(view), null, context);
            Save();
            return view;
        }
    }

    public L12AlternateArtView SaveAlternateArtMetadata(L12AccountView actor, L12AlternateArtMetadataDraft draft,
        L12AdminAuditContext? context = null)
    {
        RequireLocalGalleryDefinitions();
        lock (_gate)
        {
            var artId = draft.AlternateArtId?.Trim() ?? string.Empty;
            var before = FindAlternateArtLocked(artId, true) ?? throw new KeyNotFoundException("异画不存在");
            var productIds = NormalizeIds(draft.ProductIds).Select(ResolveMergedProductIdLocked)
                .Distinct(StringComparer.Ordinal).ToArray();
            var rarityIds = NormalizeIds(draft.RarityIds);
            var knownProducts = AllAlternateArtProductsLocked().Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
            if (productIds.Any(id => !knownProducts.Contains(id))) throw new ArgumentException("异画归属产品不存在");
            var knownRarities = _data.AlternateArtRarities.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
            if (rarityIds.Any(id => !knownRarities.Contains(id))) throw new ArgumentException("异画罕贵不存在");
            var row = _data.AlternateArtMetadata.FirstOrDefault(item => item.AlternateArtId == artId);
            if (row is null)
            {
                row = new AlternateArtMetadataRow { AlternateArtId = artId };
                _data.AlternateArtMetadata.Add(row);
            }
            row.ProductIds = productIds.ToList();
            row.RarityIds = rarityIds.ToList();
            // Null means an older client omitted the field and must not erase newer data.
            // An explicit empty string is the supported clear operation.
            if (draft.Artist is not null) row.Artist = LimitSiteText(draft.Artist, 120);
            if (draft.Collaboration is not null) row.Collaboration = LimitSiteText(draft.Collaboration, 120);
            row.UpdatedByAccountId = actor.Id;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            var after = FindAlternateArtLocked(artId, true)!;
            AddAdminAudit(actor, "alternate-art-metadata", "update", artId,
                System.Text.Json.JsonSerializer.Serialize(before), System.Text.Json.JsonSerializer.Serialize(after), null, context);
            Save();
            return after;
        }
    }

    public L12AlternateArtView SaveAlternateArtImage(L12AccountView actor, L12AlternateArtImageDraft draft,
        L12AdminAuditContext? context = null)
    {
        RequireLocalGalleryDefinitions();
        lock (_gate)
        {
            var artId = draft.AlternateArtId?.Trim() ?? string.Empty;
            var before = FindAlternateArtLocked(artId, true) ?? throw new KeyNotFoundException("异画不存在");
            var mediaId = draft.MediaAssetId?.Trim() ?? string.Empty;
            SiteMediaRow? media = null;
            if (!string.IsNullOrWhiteSpace(mediaId))
            {
                media = ActiveMedia(mediaId) ?? throw new ArgumentException("异画素材不存在或已删除");
                if (!string.Equals(media.Kind, "card-art", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("异画必须使用“卡牌异画”素材上传入口的图片");
            }

            var official = _officialAlternateArts.ContainsKey(artId);
            if (official)
            {
                var metadata = _data.AlternateArtMetadata.FirstOrDefault(item => item.AlternateArtId == artId);
                if (metadata is null)
                {
                    var definition = _officialAlternateArts[artId];
                    metadata = new AlternateArtMetadataRow
                    {
                        AlternateArtId = artId,
                        ProductIds = definition.ProductNames.Select(value => $"catalog:{value}").ToList(),
                        RarityIds = definition.RarityCodes.Select(CatalogRarityId).ToList(),
                    };
                    _data.AlternateArtMetadata.Add(metadata);
                }
                metadata.ImageMediaAssetId = media?.Id ?? string.Empty;
                metadata.UpdatedByAccountId = actor.Id;
                metadata.UpdatedAt = DateTimeOffset.UtcNow;
            }
            else
            {
                if (media is null) throw new ArgumentException("上传的画廊卡图不能恢复为空图");
                var row = _data.AlternateArts.First(item => item.Id == artId);
                row.MediaAssetId = media.Id;
                row.UpdatedAt = DateTimeOffset.UtcNow;
            }

            var after = FindAlternateArtLocked(artId, true)!;
            AddAdminAudit(actor, "alternate-art-image", official && media is null ? "restore-catalog-image" : "replace-image",
                artId, System.Text.Json.JsonSerializer.Serialize(before),
                System.Text.Json.JsonSerializer.Serialize(after), null, context);
            Save();
            return after;
        }
    }

    public L12AlternateArtSearchPage SearchAlternateArts(string? name, string? artCode, string? baseCard,
        int page = 1, int pageSize = 20, bool includeInactive = true)
    {
        lock (_gate)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var nameTerm = LimitSiteText(name, 100);
            var codeTerm = LimitSiteText(artCode, 80);
            var baseTerm = LimitSiteText(baseCard, 100);
            var query = AlternateArtDefinitionsLocked(true, includeInactive, requireAvailable: true);
            if (!string.IsNullOrWhiteSpace(nameTerm))
                query = query.Where(row => row.DisplayName.Contains(nameTerm, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(codeTerm))
                query = query.Where(row => row.ArtCode.Contains(codeTerm, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(baseTerm))
                query = query.Where(row => row.BaseCardId.Contains(baseTerm, StringComparison.OrdinalIgnoreCase)
                    || row.BaseCardName.Contains(baseTerm, StringComparison.OrdinalIgnoreCase));
            var ordered = OrderGalleryArts(query).ToArray();
            return new L12AlternateArtSearchPage(ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
                ordered.Length, page, pageSize);
        }
    }

    public IReadOnlyList<L12AlternateArtView> OwnedAlternateArts(string accountId)
    {
        lock (_gate)
        {
            var grants = _data.AlternateArtGrants.Where(row => row.AccountId == accountId && row.RevokedAt is null)
                .GroupBy(row => row.AlternateArtId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.OrderBy(row => row.GrantedAt).First(),
                    StringComparer.OrdinalIgnoreCase);
            return AlternateArtDefinitionsLocked(false, false)
                .Where(row => grants.ContainsKey(row.Id) && IsGrantableAlternateArtDefinition(row))
                .Select(row =>
                {
                    var grant = grants[row.Id];
                    return row with
                    {
                        GrantedAt = grant.GrantedAt,
                        GrantReason = AlternateArtGrantReason(grant),
                    };
                })
                .OrderBy(row => row.ArtCode, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }

    public IReadOnlyList<L12AlternateArtGrantNotificationView> PendingAlternateArtGrantNotifications(string accountId)
    {
        lock (_gate)
        {
            var definitions = SharedAlternateArtDefinitionsLocked();
            return _data.AlternateArtGrants.Where(row => row.AccountId == accountId && row.RevokedAt is null
                    && row.NotificationSeenAt is null)
                .OrderBy(row => row.GrantedAt).Take(20)
                .Select(row =>
                {
                    var art = FindActiveAlternateArtLocked(row.AlternateArtId, definitions);
                    return art is null || !IsGrantableAlternateArtDefinition(art) ? null : new L12AlternateArtGrantNotificationView(row.Id, art.Id,
                        art.DisplayName, art.ArtCode, art.BaseCardId, art.BaseCardName, AlternateArtGrantReason(row),
                        row.GrantedAt, art.ImageUrl, art.ThumbnailUrl, art.CardImageId, art.BuiltIn);
                })
                .Where(row => row is not null).Cast<L12AlternateArtGrantNotificationView>().ToArray();
        }
    }

    public void AcknowledgeAlternateArtGrantNotification(string accountId, string grantId)
    {
        lock (_gate)
        {
            var row = _data.AlternateArtGrants.FirstOrDefault(item => item.Id == grantId
                && item.AccountId == accountId && item.RevokedAt is null)
                ?? throw new KeyNotFoundException("异画权益提示不存在");
            if (row.NotificationSeenAt is not null) return;
            row.NotificationSeenAt = DateTimeOffset.UtcNow;
            Save();
        }
    }

    public L12AlternateArtView SaveAlternateArt(L12AccountView actor, L12AlternateArtDraft draft,
        L12AdminAuditContext? context = null)
    {
        RequireLocalGalleryDefinitions();
        lock (_gate)
        {
            var existing = string.IsNullOrWhiteSpace(draft.Id) ? null : _data.AlternateArts.FirstOrDefault(item => item.Id == draft.Id);
            if (!string.IsNullOrWhiteSpace(draft.Id) && _officialAlternateArts.ContainsKey(draft.Id))
                throw new ArgumentException("内置异画由卡牌图库管理，不能在此编辑");
            var artCode = LimitSiteText(draft.ArtCode, 80).ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(artCode) && existing is null) throw new ArgumentException("新异画必须设置独立编号");
            if (!string.IsNullOrWhiteSpace(artCode) && (_officialAlternateArts.Values.Any(item =>
                    item.ArtCode.Equals(artCode, StringComparison.OrdinalIgnoreCase))
                || _data.AlternateArts.Any(item => item.Id != draft.Id
                    && item.ArtCode.Equals(artCode, StringComparison.OrdinalIgnoreCase))))
                throw new ArgumentException("异画编号已被使用");
            var kind = draft.Kind?.Trim().ToLowerInvariant() == "gallery-card" ? "gallery-card" : "alternate-art";
            if (existing is not null && !string.Equals(existing.Kind, kind, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("画廊条目创建后不能在异画与独立联动卡之间切换类型");
            var baseCardId = draft.BaseCardId?.Trim() ?? string.Empty;
            L12CardDefinition? baseCard = null;
            if (kind == "alternate-art" && !_officialCards.TryGetValue(baseCardId, out baseCard))
                throw new ArgumentException("异画必须绑定到现有的规则卡牌编号");
            if (kind == "gallery-card") baseCardId = string.Empty;
            // Existing rows change their image only through SaveAlternateArtImage. Keeping the current media here
            // prevents a stale metadata editor from reverting a newer image replacement made in another session.
            var media = ActiveMedia(existing?.MediaAssetId ?? draft.MediaAssetId)
                ?? throw new ArgumentException("异画素材不存在或已删除");
            if (!string.Equals(media.Kind, "card-art", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("异画必须使用“卡牌异画”素材上传入口的图片");
            // 异画是原卡的外观权益，名称属于规则卡牌身份，不能由上传表单另造或改写。
            var displayName = kind == "alternate-art" ? LimitSiteText(baseCard!.NameZh, 100)
                : LimitSiteText(draft.DisplayName, 100);
            if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("独立联动卡必须填写名称");
            var information = kind == "gallery-card" && draft.CardInformation is not null
                ? NormalizeGalleryCardInformation(draft.CardInformation) : existing?.CardInformation;
            var productId = RemoveProductSourcePrefix(draft.ProductId, "legacy:");
            if (!string.IsNullOrWhiteSpace(productId) && !_data.AlternateArtProducts.Any(item => item.Id == productId && item.Active))
                throw new ArgumentException("异画归属产品不存在或已停用");
            var row = existing;
            var previous = row is null ? null : System.Text.Json.JsonSerializer.Serialize(ToAlternateArtView(row, true));
            if (row is null)
            {
                row = new AlternateArtRow { CreatedByAccountId = actor.Id };
                _data.AlternateArts.Add(row);
            }
            row.BaseCardId = baseCardId;
            row.ArtCode = artCode;
            row.DisplayName = displayName;
            row.Kind = kind;
            row.Effect = LimitSiteText(draft.Effect, 2000);
            if (kind == "gallery-card") row.CardInformation = information;
            row.MediaAssetId = media.Id;
            row.ProductId = productId;
            row.Active = draft.Active;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            if (!string.IsNullOrWhiteSpace(productId))
            {
                var metadata = _data.AlternateArtMetadata.FirstOrDefault(item => item.AlternateArtId == row.Id);
                if (metadata is null)
                {
                    metadata = new AlternateArtMetadataRow { AlternateArtId = row.Id };
                    _data.AlternateArtMetadata.Add(metadata);
                }
                metadata.ProductIds = [$"legacy:{productId}"];
                metadata.UpdatedByAccountId = actor.Id;
                metadata.UpdatedAt = DateTimeOffset.UtcNow;
            }
            var view = ToAlternateArtView(row, true);
            AddAdminAudit(actor, "alternate-art", previous is null ? "create" : "update", row.Id, previous,
                System.Text.Json.JsonSerializer.Serialize(view), null, context);
            Save();
            return view;
        }
    }

    private static L12GalleryCardInformation? NormalizeGalleryCardInformation(L12GalleryCardInformation information)
    {
        if (new[] { information.Cost, information.Troops, information.Hp, information.DisasterLevel,
                information.TrialValue, information.DeckLimit }.Any(value => value < 0))
            throw new ArgumentException("卡牌展示数值不能为负数；不填写时请留空");
        string? Text(string? value, int length) => string.IsNullOrWhiteSpace(value) ? null : LimitSiteText(value, length);
        var traits = information.Traits?.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => LimitSiteText(value, 80)).Distinct(StringComparer.Ordinal).ToArray();
        if (traits is { Length: > 32 }) throw new ArgumentException("卡牌特征最多填写32项");
        var normalized = information with
        {
            CardType = Text(information.CardType, 80), Faction = Text(information.Faction, 120),
            Profession = Text(information.Profession, 120), Traits = traits is { Length: > 0 } ? traits : null,
        };
        return normalized == new L12GalleryCardInformation() ? null : normalized;
    }

    public L12AlternateArtGrantView GrantAlternateArt(L12AccountView actor, L12AlternateArtGrantDraft draft,
        L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var art = RequireGrantableAlternateArtLocked(draft.AlternateArtId);
            var accountId = draft.AccountId?.Trim() ?? string.Empty;
            var account = _data.Accounts.FirstOrDefault(row => row.Id == accountId && !row.Deleted)
                ?? throw new KeyNotFoundException("目标玩家不存在");
            if (account.Disabled) throw new ArgumentException("目标玩家账号已禁用，不能派发异画");
            var source = draft.SourceKind?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!AlternateArtGrantSources.Contains(source)) throw new ArgumentException("派发来源必须为 manual、rank-reached、season-final 或 event");
            var reference = LimitSiteText(draft.SourceReference, 240);
            var row = _data.AlternateArtGrants.FirstOrDefault(item => item.AccountId == account.Id && item.AlternateArtId == art.Id
                && item.RevokedAt is null && string.Equals(item.SourceKind, source, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.SourceReference, reference, StringComparison.Ordinal));
            if (row is null)
            {
                row = new AlternateArtGrantRow { AccountId = account.Id, AlternateArtId = art.Id, GrantedByAccountId = actor.Id };
                _data.AlternateArtGrants.Add(row);
            }
            row.SourceKind = source;
            row.SourceReference = reference;
            row.RecipientReason = reference;
            row.GrantedAt = DateTimeOffset.UtcNow;
            row.NotificationSeenAt = null;
            row.RevokedAt = null;
            row.RevokedByAccountId = null;
            var view = ToAlternateArtGrantView(row);
            AddAdminAudit(actor, "alternate-art-grant", "grant", row.Id, null,
                $"art={art.Id};account={account.Id};source={source};reference={reference}", null, context);
            Save();
            return view;
        }
    }

    public void RevokeAlternateArtGrant(L12AccountView actor, string grantId, L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var row = _data.AlternateArtGrants.FirstOrDefault(item => item.Id == grantId)
                ?? throw new KeyNotFoundException("异画权益记录不存在");
            if (row.RevokedAt is not null) return;
            row.RevokedAt = DateTimeOffset.UtcNow;
            row.RevokedByAccountId = actor.Id;
            AddAdminAudit(actor, "alternate-art-grant", "revoke", row.Id, row.AlternateArtId, row.AccountId, null, context);
            Save();
        }
    }

    public IReadOnlyList<L12AlternateArtGrantView> AlternateArtGrants(string? username = null)
    {
        lock (_gate)
        {
            var accounts = _data.Accounts.ToDictionary(row => row.Id, row => row.Username, StringComparer.Ordinal);
            return _data.AlternateArtGrants.Where(row => string.IsNullOrWhiteSpace(username)
                    || (accounts.TryGetValue(row.AccountId, out var name) && string.Equals(name, username.Trim(), StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(row => row.GrantedAt).Take(1000)
                .Select(row => ToAlternateArtGrantView(row, accounts.GetValueOrDefault(row.AccountId))).ToArray();
        }
    }

    public L12AlternateArtGrantSearchPage SearchAlternateArtGrants(string? query, string? sourceKind,
        string? state, int page = 1, int pageSize = 20)
    {
        lock (_gate)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var queryTerm = LimitSiteText(query, 160);
            var sourceTerm = LimitSiteText(sourceKind, 80).ToLowerInvariant();
            var stateTerm = LimitSiteText(state, 20).ToLowerInvariant();
            if (stateTerm is not ("" or "active" or "revoked"))
                throw new ArgumentException("异画权益状态筛选无效");

            var accounts = _data.Accounts.ToDictionary(row => row.Id, row => row.Username, StringComparer.Ordinal);
            var artNames = AlternateArtDefinitionsLocked(true, true, requireAvailable: true)
                .ToDictionary(row => row.Id, row => row.DisplayName, StringComparer.Ordinal);
            IEnumerable<AlternateArtGrantRow> rows = _data.AlternateArtGrants;
            if (!string.IsNullOrWhiteSpace(sourceTerm))
                rows = rows.Where(row => string.Equals(row.SourceKind, sourceTerm, StringComparison.OrdinalIgnoreCase));
            if (stateTerm == "active") rows = rows.Where(row => row.RevokedAt is null);
            else if (stateTerm == "revoked") rows = rows.Where(row => row.RevokedAt is not null);
            if (!string.IsNullOrWhiteSpace(queryTerm))
            {
                rows = rows.Where(row =>
                    (accounts.TryGetValue(row.AccountId, out var username)
                        && username.Contains(queryTerm, StringComparison.OrdinalIgnoreCase))
                    || row.AlternateArtId.Contains(queryTerm, StringComparison.OrdinalIgnoreCase)
                    || (artNames.TryGetValue(row.AlternateArtId, out var artName)
                        && artName.Contains(queryTerm, StringComparison.OrdinalIgnoreCase))
                    || row.SourceReference.Contains(queryTerm, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = rows.OrderByDescending(row => row.GrantedAt).ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();
            var pages = Math.Max(1, (int)Math.Ceiling(ordered.Length / (double)pageSize));
            page = Math.Clamp(page, 1, pages);
            var items = ordered.Skip((page - 1) * pageSize).Take(pageSize)
                .Select(row => ToAlternateArtGrantView(row, accounts.GetValueOrDefault(row.AccountId))).ToArray();
            return new(items, ordered.Length, page, pageSize);
        }
    }

    public IReadOnlyList<L12AlternateArtAwardRuleView> AlternateArtAwardRules()
    {
        lock (_gate) return _data.AlternateArtAwardRules.OrderByDescending(row => row.UpdatedAt)
            .Select(ToAlternateArtAwardRuleView).ToArray();
    }

    public L12AlternateArtAwardRuleView SaveAlternateArtAwardRule(L12AccountView actor,
        L12AlternateArtAwardRuleDraft draft, L12AdminAuditContext? context = null)
    {
        return ExecuteAdminTransaction(() =>
        {
            var row = string.IsNullOrWhiteSpace(draft.Id) ? null : _data.AlternateArtAwardRules.FirstOrDefault(item => item.Id == draft.Id);
            var kind = draft.Kind?.Trim().ToLowerInvariant() ?? string.Empty;
            var seasonId = LimitSiteText(draft.SeasonId, 100);
            var eventId = LimitSiteText(draft.EventId, 160);
            var masterId = LimitSiteText(draft.MasterId, 100);
            // Stopping an existing unchanged local rule does not grant anything and must remain
            // possible after its public definition disappears. No creation, rebinding, reactivation
            // or other business-field edit may use this narrowly scoped exception.
            var localDeactivation = _sharedGallery is not null && row is { Active: true } && !draft.Active
                && row.AlternateArtId == draft.AlternateArtId && row.Kind == kind
                && row.SeasonId == seasonId && row.EventId == eventId && row.MasterId == masterId
                && row.MinimumTierIndex == draft.MinimumTierIndex;
            var artId = row?.AlternateArtId ?? string.Empty;
            IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null;
            if (!localDeactivation)
            {
                definitions = SharedAlternateArtDefinitionsLocked(requireAvailable: true);
                var art = FindAlternateArtLocked(draft.AlternateArtId, definitions: definitions)
                    ?? throw new KeyNotFoundException("异画不存在");
                if (art.Kind == "gallery-card") throw new ArgumentException("独立联动卡不能设置异画发放规则");
                if (_sharedGallery is not null && (!art.Active || !IsGrantableAlternateArtDefinition(art)))
                    throw new ArgumentException("共享异画未启用或未绑定测试服现有规则卡牌");
                artId = art.Id;
            }
            if (!AlternateArtAwardKinds.Contains(kind)) throw new ArgumentException("发放规则类型无效");
            // 最强主宰规则允许不填赛季＝长期生效（用户 2026-11-27：长期配置，且新主宰上线后
            // 仍可在后台补建规则）；段位与普通赛季结算规则仍必须绑定具体赛季。
            if (kind is "rank-reached" or "season-final" && string.IsNullOrWhiteSpace(seasonId))
                throw new ArgumentException("段位和赛季结算规则必须填写赛季编号");
            if (kind == "event" && string.IsNullOrWhiteSpace(eventId)) throw new ArgumentException("活动规则必须填写活动编号");
            if (draft.MinimumTierIndex is < 0 or > 4) throw new ArgumentException("最低段位只能为 0 至 4");
            var previous = row is null ? null : System.Text.Json.JsonSerializer.Serialize(ToAlternateArtAwardRuleView(row));
            if (row is null)
            {
                row = new AlternateArtAwardRuleRow { CreatedByAccountId = actor.Id };
                _data.AlternateArtAwardRules.Add(row);
            }
            row.AlternateArtId = artId;
            row.Kind = kind;
            row.SeasonId = seasonId;
            row.EventId = eventId;
            row.MasterId = masterId;
            row.MinimumTierIndex = draft.MinimumTierIndex;
            row.Active = draft.Active;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            BackfillRankReachedAlternateArtRuleLocked(row, definitions);
            var view = ToAlternateArtAwardRuleView(row);
            AddAdminAudit(actor, "alternate-art-award-rule", previous is null ? "create" : "update", row.Id,
                previous, System.Text.Json.JsonSerializer.Serialize(view), null, context);
            Save();
            return view;
        });
    }

    private void BackfillRankReachedAlternateArtRuleLocked(AlternateArtAwardRuleRow rule,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions)
    {
        if (!rule.Active || rule.Kind != "rank-reached" ||
            FindActiveAlternateArtLocked(rule.AlternateArtId, definitions) is not { } art ||
            !IsGrantableAlternateArtDefinition(art)) return;

        // A zero-game faction selection has not reached the settlement award entry.
        // A first settled game is enough; completing placement is not required there.
        var accounts = _data.Accounts.Where(row => !row.Disabled && !row.Deleted)
            .Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        var granted = _data.AlternateArtGrants.Where(row => row.RevokedAt is null &&
                row.AlternateArtId == art.Id &&
                string.Equals(row.SourceKind, "rank-reached", StringComparison.OrdinalIgnoreCase))
            .Select(row => (row.AccountId, row.SourceReference)).ToHashSet();
        foreach (var profile in _data.RankedProfiles.Where(row => accounts.Contains(row.AccountId) &&
                     SeasonIdsEqual(row.SeasonId, rule.SeasonId) && !string.IsNullOrWhiteSpace(row.Faction) &&
                     row.PlacementPlayed + row.Wins + row.Losses > 0 && TierIndex(row) >= rule.MinimumTierIndex))
        {
            // Keep exactly the future-settlement key, including the profile's canonical season.
            if (!granted.Add((profile.AccountId, profile.SeasonId))) continue;
            CreateAlternateArtGrantLocked(profile.AccountId, art.Id, "rank-reached", profile.SeasonId, "system");
            StorageFailureInjector?.Invoke("after-rank-reached-rule-backfill-grant");
        }
    }

    public IReadOnlyList<L12AlternateArtGrantView> DispatchAlternateArtEvent(L12AccountView actor,
        L12AlternateArtEventDispatchDraft draft, L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var rule = _data.AlternateArtAwardRules.FirstOrDefault(row => row.Id == draft.RuleId && row.Active && row.Kind == "event")
                ?? throw new KeyNotFoundException("可执行的活动异画规则不存在");
            var accountIds = (draft.AccountIds ?? []).Select(value => value?.Trim()).Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal).Take(500).ToArray();
            if (accountIds.Length == 0) throw new ArgumentException("请至少选择一个玩家账号");
            var accounts = accountIds.Select(accountId => _data.Accounts.FirstOrDefault(row => row.Id == accountId && !row.Deleted)
                ?? throw new KeyNotFoundException($"目标玩家不存在：{accountId}")).ToArray();
            var disabled = accounts.FirstOrDefault(account => account.Disabled);
            if (disabled is not null) throw new ArgumentException($"目标玩家账号已禁用：{disabled.Id}");
            var definitions = SharedAlternateArtDefinitionsLocked(requireAvailable: true);
            RequireGrantableAlternateArtLocked(rule.AlternateArtId, definitions);
            var views = new List<L12AlternateArtGrantView>();
            foreach (var account in accounts)
            {
                var grant = GrantAlternateArtToAccountLocked(account.Id, rule.AlternateArtId, "event", rule.EventId, actor.Id, definitions);
                views.Add(ToAlternateArtGrantView(grant));
            }
            AddAdminAudit(actor, "alternate-art-award-rule", "dispatch-event", rule.Id, null,
                $"event={rule.EventId};players={accountIds.Length}", null, context);
            Save();
            return views;
        }
    }

    public L12AlternateArtRankedParticipantDispatchPreview PreviewRankedParticipantAlternateArtDispatch(
        L12AlternateArtRankedParticipantDispatchDraft draft)
    {
        lock (_gate)
        {
            var art = RequireGrantableAlternateArtLocked(draft.AlternateArtId);
            // 空值只表示“本赛季”，绝不再隐式扩展为所有历史赛季。
            // 历史赛季同时读取归档档案与主宰战绩，保证已经结算的赛季仍可补发。
            var requestedSeasonId = LimitSiteText(draft.SeasonId, 100);
            var seasonId = string.IsNullOrWhiteSpace(requestedSeasonId)
                ? RequireOperationsConfig().Season.Id
                : requestedSeasonId;
            var sourceReference = $"ranked-participants:{seasonId}";
            var accounts = RankedParticipantAccountIdsLocked(seasonId)
                .Where(accountId => _data.Accounts.Any(account => account.Id == accountId && !account.Deleted)).ToArray();
            var alreadyGranted = accounts.Count(accountId => _data.AlternateArtGrants.Any(row => row.AccountId == accountId
                && row.AlternateArtId == art.Id && row.RevokedAt is null && row.SourceKind == "ranked-participants"
                && row.SourceReference == sourceReference));
            return new L12AlternateArtRankedParticipantDispatchPreview(accounts.Length, alreadyGranted,
                accounts.Length - alreadyGranted, sourceReference, seasonId);
        }
    }

    public IReadOnlyList<L12AlternateArtGrantView> DispatchRankedParticipantAlternateArt(L12AccountView actor,
        L12AlternateArtRankedParticipantDispatchDraft draft, L12AdminAuditContext? context = null)
    {
        lock (_gate)
        {
            var definitions = SharedAlternateArtDefinitionsLocked(requireAvailable: true);
            var preview = PreviewRankedParticipantAlternateArtDispatch(draft);
            var accounts = RankedParticipantAccountIdsLocked(preview.SeasonId)
                .Where(accountId => _data.Accounts.Any(account => account.Id == accountId && !account.Deleted)).ToArray();
            var grants = accounts.Select(accountId => ToAlternateArtGrantView(GrantAlternateArtToAccountLocked(accountId,
                draft.AlternateArtId, "ranked-participants", preview.SourceReference, actor.Id, definitions))).ToArray();
            AddAdminAudit(actor, "alternate-art-grant", "dispatch-ranked-participants", draft.AlternateArtId, null,
                $"source={preview.SourceReference};eligible={preview.EligibleAccounts};new={preview.ToGrant}", null, context);
            Save();
            return grants;
        }
    }

    private IReadOnlyCollection<string> RankedParticipantAccountIdsLocked(string seasonId)
        => _data.RankedProfiles.Where(row => SeasonIdsEqual(row.SeasonId, seasonId)
                && row.PlacementPlayed + row.Wins + row.Losses > 0)
            .Select(row => row.AccountId)
            .Concat(_data.RankedProfileHistory.Where(row => SeasonIdsEqual(row.SeasonId, seasonId)
                    && row.PlacementPlayed + row.Wins + row.Losses > 0)
                .Select(row => row.AccountId))
            .Concat(_data.RankedMasterRecords.Where(row => SeasonIdsEqual(row.SeasonId, seasonId)
                    && row.Games > 0)
                .Select(row => row.AccountId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private IReadOnlyDictionary<string, L12AlternateArtView>? CaptureSharedAlternateArtAwardDefinitionsLocked(
        string seasonId, bool seasonFinal)
    {
        if (_sharedGallery is null) return null;
        var hasRules = _data.AlternateArtAwardRules.Any(row => row.Active && (seasonFinal
            ? row.Kind == "season-final" && SeasonIdsEqual(row.SeasonId, seasonId)
              || row.Kind == "master-champion-season-final" && MasterChampionRuleAppliesToSeason(row, seasonId)
            : row.Kind == "rank-reached" && SeasonIdsEqual(row.SeasonId, seasonId)));
        return hasRules ? SharedAlternateArtDefinitionsLocked(requireAvailable: true) : null;
    }

    /// <summary>最强主宰发放规则的赛季匹配：赛季留空表示对每个赛季都生效（长期配置）。</summary>
    /// <summary>某赛季结算发过异画的账号，用于开季推送通知。</summary>
    internal IReadOnlyList<string> SeasonAwardAlternateArtAccountIds(string seasonId)
    {
        lock (_gate)
        {
            var prefix = seasonId + ":";
            return _data.AlternateArtGrants
                .Where(row => row.RevokedAt is null
                    && (row.SourceKind == "season-final" && SeasonIdsEqual(row.SourceReference, seasonId)
                        || row.SourceKind == "master-champion-season-final"
                        && (row.SourceReference?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ?? false)))
                .Select(row => row.AccountId)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    private static bool MasterChampionRuleAppliesToSeason(AlternateArtAwardRuleRow rule, string seasonId)
        => string.IsNullOrWhiteSpace(rule.SeasonId) || SeasonIdsEqual(rule.SeasonId, seasonId);

    private void ApplyRankReachedAlternateArtAwardsLocked(string accountId, string seasonId, int tierIndex,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions)
    {
        var rules = _data.AlternateArtAwardRules.Where(row => row.Active && row.Kind == "rank-reached"
                     && SeasonIdsEqual(row.SeasonId, seasonId)
                     && tierIndex >= row.MinimumTierIndex).ToArray();
        foreach (var rule in rules)
            if (IsActiveGrantableAlternateArt(rule.AlternateArtId, definitions))
                GrantAlternateArtToAccountLocked(accountId, rule.AlternateArtId, "rank-reached", seasonId, "system", definitions);
    }

    private void ApplySeasonFinalAlternateArtAwardsLocked(string accountId, string seasonId, int tierIndex,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions, string seasonName = "")
    {
        var rules = _data.AlternateArtAwardRules.Where(row => row.Active && row.Kind == "season-final"
                     && SeasonIdsEqual(row.SeasonId, seasonId)
                     && tierIndex >= row.MinimumTierIndex).ToArray();
        var reason = string.IsNullOrWhiteSpace(seasonName)
            ? "恭喜获得上赛季段位奖励" : $"恭喜在{seasonName}获得段位奖励";
        foreach (var rule in rules)
            if (IsActiveGrantableAlternateArt(rule.AlternateArtId, definitions))
                GrantAlternateArtToAccountLocked(accountId, rule.AlternateArtId, "season-final", seasonId, "system",
                    definitions, reason);
    }

    private void ApplyMasterChampionSeasonFinalAlternateArtAwardsLocked(
        IReadOnlyDictionary<string, RankedMasterRecordRow> champions, string seasonId,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions, string seasonName = "")
    {
        var rules = _data.AlternateArtAwardRules.Where(row => row.Active && row.Kind == "master-champion-season-final"
                     && MasterChampionRuleAppliesToSeason(row, seasonId)).ToArray();
        foreach (var rule in rules)
        {
            if (!IsActiveGrantableAlternateArt(rule.AlternateArtId, definitions)) continue;
            foreach (var champion in champions.Values.Where(item => string.IsNullOrWhiteSpace(rule.MasterId)
                         || item.MasterId.Equals(rule.MasterId, StringComparison.OrdinalIgnoreCase)))
            {
                var masterName = _officialCards.TryGetValue(champion.MasterId, out var masterCard)
                    && !string.IsNullOrWhiteSpace(masterCard.NameZh) ? masterCard.NameZh : "最强主宰";
                var reason = string.IsNullOrWhiteSpace(seasonName)
                    ? $"恭喜获得{masterName}最强称号" : $"恭喜在{seasonName}获得{masterName}最强称号";
                GrantAlternateArtToAccountLocked(champion.AccountId, rule.AlternateArtId,
                    "master-champion-season-final", $"{seasonId}:{champion.MasterId}", "system", definitions, reason);
            }
        }
    }

    /// <summary>
    /// 测试接缝：直接按当前「最强主宰」事实派发一次赛季结算异画。
    /// 完整赛季归档要走存储事务、租约与就绪编排，单测无法稳定驱动（用户 2026-11-27 要求补这条端到端用例）。
    /// </summary>
    internal IReadOnlyList<L12AlternateArtGrantView> ApplyMasterChampionSeasonFinalAwardsForTests(string seasonId)
    {
        lock (_gate)
        {
            var definitions = SharedAlternateArtDefinitionsLocked(requireAvailable: false);
            ApplyMasterChampionSeasonFinalAlternateArtAwardsLocked(CurrentMasterChampions(), seasonId, definitions);
            Save();
            return AlternateArtGrants();
        }
    }

    private bool IsActiveGrantableAlternateArt(string alternateArtId,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null)
        => FindActiveAlternateArtLocked(alternateArtId, definitions) is { } art && IsGrantableAlternateArtDefinition(art);

    private bool IsGrantableAlternateArtDefinition(L12AlternateArtView art)
        => art.Kind == "alternate-art" && (_sharedGallery is null || _officialCards.ContainsKey(art.BaseCardId));

    private L12AlternateArtView RequireGrantableAlternateArtLocked(string alternateArtId,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null)
    {
        definitions ??= SharedAlternateArtDefinitionsLocked(requireAvailable: true);
        var art = FindActiveAlternateArtLocked(alternateArtId, definitions)
            ?? throw new KeyNotFoundException("异画不存在或未启用");
        if (art.Kind == "gallery-card")
            throw new ArgumentException("独立联动卡仅用于画廊展示，不能派发为异画权益");
        if (!IsGrantableAlternateArtDefinition(art))
            throw new ArgumentException("异画必须绑定测试服现有规则卡牌，公开展示不会增加可对战卡池");
        return art;
    }

    private AlternateArtGrantRow GrantAlternateArtToAccountLocked(string accountId, string alternateArtId,
        string sourceKind, string sourceReference, string grantedByAccountId,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null, string? recipientReason = null)
    {
        var art = RequireGrantableAlternateArtLocked(alternateArtId, definitions);
        var row = _data.AlternateArtGrants.FirstOrDefault(item => item.AccountId == accountId && item.AlternateArtId == art.Id
            && item.RevokedAt is null && string.Equals(item.SourceKind, sourceKind, StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.SourceReference, sourceReference, StringComparison.Ordinal));
        if (row is not null) return row;
        return CreateAlternateArtGrantLocked(accountId, art.Id, sourceKind, sourceReference, grantedByAccountId,
            recipientReason);
    }

    private AlternateArtGrantRow CreateAlternateArtGrantLocked(string accountId, string alternateArtId,
        string sourceKind, string sourceReference, string grantedByAccountId, string? recipientReason = null)
    {
        var row = new AlternateArtGrantRow { AccountId = accountId, AlternateArtId = alternateArtId, SourceKind = sourceKind,
            SourceReference = sourceReference, GrantedByAccountId = grantedByAccountId,
            RecipientReason = recipientReason ?? string.Empty };
        _data.AlternateArtGrants.Add(row);
        return row;
    }

    internal IReadOnlyDictionary<string, string> ResolveOwnedAlternateArtUrls(string? accountId,
        IReadOnlyDictionary<string, string>? selections,
        IReadOnlyDictionary<string, List<string>>? copies = null)
    {
        if (string.IsNullOrWhiteSpace(accountId)
            || ((selections is null || selections.Count == 0) && (copies is null || copies.Count == 0)))
            return new Dictionary<string, string>();
        lock (_gate)
        {
            var definitions = SharedAlternateArtDefinitionsLocked();
            var owned = OwnedAlternateArtIdsLocked(accountId);
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var selection in (selections ?? new Dictionary<string, string>()).Take(128))
            {
                var art = FindActiveAlternateArtLocked(selection.Value, definitions);
                if (art is not null && IsGrantableAlternateArtDefinition(art) && owned.Contains(art.Id)
                    && string.Equals(art.BaseCardId, selection.Key, StringComparison.OrdinalIgnoreCase))
                    result[art.BaseCardId] = AlternateArtSelectionUrl(art);
            }
            foreach (var group in (copies ?? new Dictionary<string, List<string>>()).Take(128))
            {
                for (var index = 0; index < group.Value.Count && index < 50; index++)
                {
                    var artId = group.Value[index];
                    if (string.IsNullOrWhiteSpace(artId)) continue;
                    var art = FindActiveAlternateArtLocked(artId, definitions);
                    if (art is null || !IsGrantableAlternateArtDefinition(art) || !owned.Contains(art.Id)
                        || !string.Equals(art.BaseCardId, group.Key, StringComparison.OrdinalIgnoreCase)) continue;
                    result[$"{art.BaseCardId}#{index + 1}"] = AlternateArtSelectionUrl(art);
                }
            }
            return result;
        }
    }

    private (Dictionary<string, string> Selections, Dictionary<string, List<string>> Copies)
        PrepareDeckAlternateArtsLocked(string accountId, L12PresetDeckDefinition deck)
    {
        // Source failure is not an instruction to erase saved appearance preferences. Preflight
        // once, before adding a row or touching its revision/content, and use that snapshot twice.
        var definitions = SharedAlternateArtDefinitionsLocked(requireAvailable:
            deck.AlternateArtSelections?.Count > 0 || deck.AlternateArtCopies?.Count > 0);
        return (SanitizeOwnedAlternateArtSelections(accountId, deck.AlternateArtSelections, definitions),
            SanitizeOwnedAlternateArtCopies(accountId, deck.CardIds, deck.AlternateArtCopies, definitions));
    }

    private Dictionary<string, string> SanitizeOwnedAlternateArtSelections(string accountId,
        IReadOnlyDictionary<string, string>? selections,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null)
    {
        if (selections is null || selections.Count == 0) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        definitions ??= SharedAlternateArtDefinitionsLocked(requireAvailable: true);
        var owned = OwnedAlternateArtIdsLocked(accountId);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var selection in selections.Take(128))
        {
            var cardId = selection.Key?.Trim();
            var artId = selection.Value?.Trim();
            if (string.IsNullOrWhiteSpace(cardId) || string.IsNullOrWhiteSpace(artId)) continue;
            var art = FindActiveAlternateArtLocked(artId, definitions);
            if (art is not null && IsGrantableAlternateArtDefinition(art) && owned.Contains(art.Id)
                && string.Equals(art.BaseCardId, cardId, StringComparison.OrdinalIgnoreCase))
                result[art.BaseCardId] = art.Id;
        }
        return result;
    }

    private Dictionary<string, List<string>> SanitizeOwnedAlternateArtCopies(string accountId,
        IReadOnlyList<string> cardIds, IReadOnlyDictionary<string, List<string>>? copies,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null)
    {
        if (copies is null || copies.Count == 0) return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        definitions ??= SharedAlternateArtDefinitionsLocked(requireAvailable: true);
        var owned = OwnedAlternateArtIdsLocked(accountId);
        var cardCounts = cardIds.GroupBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in copies.Take(128))
        {
            var cardId = group.Key?.Trim() ?? string.Empty;
            if (!cardCounts.TryGetValue(cardId, out var count) || group.Value is null) continue;
            var normalized = group.Value.Take(Math.Min(50, count)).Select(value =>
            {
                var artId = value?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(artId)) return string.Empty;
                var art = FindActiveAlternateArtLocked(artId, definitions);
                return art is not null && IsGrantableAlternateArtDefinition(art) && owned.Contains(art.Id)
                    && string.Equals(art.BaseCardId, cardId, StringComparison.OrdinalIgnoreCase) ? art.Id : string.Empty;
            }).ToList();
            while (normalized.Count < count) normalized.Add(string.Empty);
            if (normalized.Any(value => !string.IsNullOrWhiteSpace(value))) result[cardId] = normalized;
        }
        return result;
    }

    private HashSet<string> OwnedAlternateArtIdsLocked(string accountId)
    {
        var owned = _data.AlternateArtGrants
            .Where(row => row.AccountId == accountId && row.RevokedAt is null)
            .Select(row => row.AlternateArtId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return owned;
    }

    private void EnsureAlternateArtMetadataState()
    {
        lock (_gate)
        {
            var changed = false;
            _data.AlternateArtMetadata ??= [];
            _data.AlternateArtProductMerges ??= [];
            _data.AlternateArtProductPreferences ??= [];
            _data.AlternateArtRarities ??= [];
            foreach (var row in _data.AlternateArtMetadata)
            {
                row.ProductIds ??= [];
                row.RarityIds ??= [];
            }
            foreach (var code in _officialAlternateArts.Values.SelectMany(item => item.RarityCodes)
                .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var id = CatalogRarityId(code);
                if (_data.AlternateArtRarities.Any(item => item.Id == id)) continue;
                _data.AlternateArtRarities.Add(new AlternateArtRarityRow
                {
                    Id = id, Code = code.ToUpperInvariant(), Name = code.ToUpperInvariant(), Active = true,
                    CreatedByAccountId = "catalog", CreatedAt = DateTimeOffset.UnixEpoch,
                    UpdatedAt = DateTimeOffset.UnixEpoch,
                });
                changed = true;
            }
            foreach (var art in _data.AlternateArts.Where(item => !string.IsNullOrWhiteSpace(item.ProductId)))
            {
                if (_data.AlternateArtMetadata.Any(item => item.AlternateArtId == art.Id)) continue;
                _data.AlternateArtMetadata.Add(new AlternateArtMetadataRow
                {
                    AlternateArtId = art.Id, ProductIds = [$"legacy:{art.ProductId}"],
                    UpdatedByAccountId = art.CreatedByAccountId, UpdatedAt = art.UpdatedAt,
                });
                changed = true;
            }
            changed |= SeparateExistingGalleryProductsLocked();
            if (changed) Save();
        }
    }

    // Constructor compatibility only; public reads never migrate or save. The
    // exact-source guard makes each alias single-use, including across restarts.
    // GalleryProductSeparationRegressionTests covers restart and existing targets.
    private bool SeparateExistingGalleryProductsLocked()
    {
        var references = _data.AlternateArtMetadata.SelectMany(row => row.ProductIds)
            .Concat(_data.AlternateArtProductPreferences.Select(row => row.ProductId))
            .Concat(_data.AlternateArtProductMerges.SelectMany(row => new[] { row.SourceProductId, row.TargetProductId }))
            .Distinct(StringComparer.Ordinal).Where(id => id.StartsWith("site:", StringComparison.Ordinal)).ToArray();
        var changed = false;
        foreach (var sourceId in references)
        {
            // Preserve existing merges and cycles. Never append a duplicate edge.
            if (_data.AlternateArtProductMerges.Any(row => row.SourceProductId == sourceId)) continue;
            var articleId = RemoveProductSourcePrefix(sourceId, "site:");
            var article = _data.Articles.FirstOrDefault(row => row.Id == articleId && row.Kind == "product");
            if (article is null) continue;
            var rowId = "gallery-site-" + articleId;
            var targetId = "legacy:" + rowId;
            var preference = _data.AlternateArtProductPreferences.FirstOrDefault(row => row.ProductId == sourceId);
            // An existing deterministic target is retained, not overwritten or
            // skipped: the historical reference still receives its missing alias.
            if (!_data.AlternateArtProducts.Any(row => row.Id == rowId))
                _data.AlternateArtProducts.Add(new AlternateArtProductRow
                {
                    Id = rowId, Name = string.IsNullOrWhiteSpace(preference?.DisplayName) ? article.Title : preference.DisplayName,
                    Active = preference?.ActiveOverride ?? true, CreatedByAccountId = "gallery-separation",
                    CreatedAt = article.CreatedAt, UpdatedAt = preference?.UpdatedAt ?? article.UpdatedAt,
                });
            if (preference is not null && !_data.AlternateArtProductPreferences.Any(row => row.ProductId == targetId))
                _data.AlternateArtProductPreferences.Add(new AlternateArtProductPreferenceRow
                {
                    ProductId = targetId, ShowInGalleryFilter = preference.ShowInGalleryFilter,
                    // Name/availability were materialized into the independent row.
                    // Do not keep an override that would mask later gallery edits.
                    ReleaseOrder = preference.ReleaseOrder, UpdatedByAccountId = preference.UpdatedByAccountId,
                    UpdatedAt = preference.UpdatedAt,
                });
            _data.AlternateArtProductMerges.Add(new AlternateArtProductMergeRow
            {
                SourceProductId = sourceId, TargetProductId = targetId, CreatedByAccountId = "gallery-separation",
                CreatedAt = article.CreatedAt, UpdatedAt = article.UpdatedAt,
            });
            changed = true;
        }
        return changed;
    }

    private IReadOnlyList<L12AlternateArtProductView> RawAlternateArtProductsLocked()
    {
        var catalog = _officialCardProducts.Values.SelectMany(value => value)
            .Concat(_officialAlternateArts.Values.SelectMany(value => value.ProductNames))
            .Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal)
            .Select(value =>
            {
                return new L12AlternateArtProductView($"catalog:{value}", value, true,
                    DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "",
                    "卡牌产品", "catalog", "active");
            });
        var legacy = _data.AlternateArtProducts.Select(ToAlternateArtProductView);
        return catalog.Concat(legacy).ToArray();
    }

    private IReadOnlyList<L12AlternateArtProductView> AllAlternateArtProductsLocked()
    {
        var mergedSources = _data.AlternateArtProductMerges.Select(item => item.SourceProductId)
            .ToHashSet(StringComparer.Ordinal);
        return RawAlternateArtProductsLocked().Where(item => !mergedSources.Contains(item.Id))
            .Select(WithGalleryFilterPreferenceLocked).ToArray();
    }

    private string ResolveMergedProductIdLocked(string id)
    {
        var current = id;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (visited.Add(current))
        {
            var merge = _data.AlternateArtProductMerges.FirstOrDefault(item => item.SourceProductId == current);
            if (merge is null) return current;
            current = merge.TargetProductId;
        }
        return id;
    }

    private IReadOnlyList<L12AlternateArtProductView> ResolveProductsLocked(IReadOnlyList<string> ids, bool admin)
    {
        var all = RawAlternateArtProductsLocked().ToDictionary(item => item.Id, StringComparer.Ordinal);
        var result = new List<L12AlternateArtProductView>();
        foreach (var id in ids.Select(ResolveMergedProductIdLocked).Distinct(StringComparer.Ordinal))
        {
            if (!all.TryGetValue(id, out var item)) continue;
            if (admin) { result.Add(item); continue; }
            if (item.Active) result.Add(item);
        }
        return result.Select(WithGalleryFilterPreferenceLocked)
            .Where(item => admin || item.Active)
            .OrderBy(item => item.ReleaseOrder).ThenBy(item => item.CategoryName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private IReadOnlyList<L12AlternateArtRarityView> ResolveRaritiesLocked(IReadOnlyList<string> ids)
    {
        var byId = _data.AlternateArtRarities.ToDictionary(item => item.Id, StringComparer.Ordinal);
        return ids.Where(byId.ContainsKey).Select(id => ToAlternateArtRarityView(byId[id])).ToArray();
    }

    private static IOrderedEnumerable<L12AlternateArtView> OrderGalleryArts(IEnumerable<L12AlternateArtView> arts)
        => arts.OrderBy(art => art.Products?.FirstOrDefault()?.ReleaseOrder ?? int.MaxValue)
            .ThenBy(art => art.Products?.FirstOrDefault()?.CategoryName ?? "", StringComparer.OrdinalIgnoreCase)
            .ThenBy(art => art.Products?.FirstOrDefault()?.Name ?? art.ProductName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(art => art.ArtCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(art => art.Id, StringComparer.Ordinal);

    private (IReadOnlyList<string> Products, IReadOnlyList<string> Rarities, string Artist, string Collaboration, string ImageMediaAssetId,
        DateTimeOffset UpdatedAt) EffectiveMetadataLocked(
        string artId, IReadOnlyList<string> defaultProducts, IReadOnlyList<string> defaultRarities)
    {
        var metadata = _data.AlternateArtMetadata.FirstOrDefault(item => item.AlternateArtId == artId);
        return metadata is null ? (defaultProducts, defaultRarities, string.Empty, string.Empty, string.Empty, DateTimeOffset.UnixEpoch)
            : (metadata.ProductIds, metadata.RarityIds, metadata.Artist, metadata.Collaboration, metadata.ImageMediaAssetId, metadata.UpdatedAt);
    }

    private L12AlternateArtView ToAlternateArtView(AlternateArtRow row, bool admin)
    {
        var defaults = string.IsNullOrWhiteSpace(row.ProductId) ? Array.Empty<string>() : [$"legacy:{row.ProductId}"];
        var metadata = EffectiveMetadataLocked(row.Id, defaults, []);
        var products = ResolveProductsLocked(metadata.Products, admin);
        var rarities = ResolveRaritiesLocked(metadata.Rarities);
        // A display DTO may be held or modified by its consumer. Its collection
        // must not alias storage or another read, even though the record is immutable.
        var information = row.Kind == "gallery-card" && row.CardInformation is { } stored
            ? stored with { Traits = stored.Traits?.ToArray() } : null;
        return new(row.Id, row.ArtCode, row.BaseCardId, row.DisplayName,
            row.MediaAssetId, SiteMediaUrl(row.MediaAssetId), SiteMediaUrl(row.MediaAssetId, "thumbnail"), row.Active,
            row.CreatedAt, row.UpdatedAt, products.FirstOrDefault()?.Id ?? "",
            products.FirstOrDefault()?.Name ?? "", "", false,
            _officialCards.TryGetValue(row.BaseCardId, out var baseCard) ? baseCard.NameZh : "",
            null, "", products, rarities, row.Kind, row.Effect, metadata.Artist, metadata.Collaboration,
            information);
    }

    private L12AlternateArtView ToAlternateArtView(L12OfficialAlternateArtDefinition row, bool admin)
    {
        var defaultProducts = row.ProductNames.Select(value => $"catalog:{value}").ToArray();
        var defaultRarities = row.RarityCodes.Select(CatalogRarityId).ToArray();
        var metadata = EffectiveMetadataLocked(row.Id, defaultProducts, defaultRarities);
        var products = ResolveProductsLocked(metadata.Products, admin);
        var rarities = ResolveRaritiesLocked(metadata.Rarities);
        var mediaId = metadata.ImageMediaAssetId;
        return new(row.Id, row.ArtCode, row.BaseCardId, row.DisplayName, mediaId,
            string.IsNullOrWhiteSpace(mediaId) ? "" : SiteMediaUrl(mediaId),
            string.IsNullOrWhiteSpace(mediaId) ? "" : SiteMediaUrl(mediaId, "thumbnail"), true,
            DateTimeOffset.UnixEpoch, metadata.UpdatedAt, products.FirstOrDefault()?.Id ?? "",
            products.FirstOrDefault()?.Name ?? "", row.CardImageId, true,
            _officialCards.TryGetValue(row.BaseCardId, out var baseCard) ? baseCard.NameZh : row.BaseCardId,
            null, "", products, rarities, Artist: metadata.Artist, Collaboration: metadata.Collaboration);
    }

    private void RequireLocalGalleryDefinitions()
    {
        if (_sharedGallery is not null)
            throw new ArgumentException("测试服共用正式图库资料，请在正式服后台管理；测试服仅管理本地权益");
    }

    private static readonly IReadOnlyDictionary<string, L12AlternateArtView> EmptySharedAlternateArts =
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, L12AlternateArtView>(
            new Dictionary<string, L12AlternateArtView>());

    private IReadOnlyDictionary<string, L12AlternateArtView>? SharedAlternateArtDefinitionsLocked(bool requireAvailable = false)
        => _sharedGallery is null ? null : requireAvailable ? _sharedGallery.RequireCurrent().ById
            : _sharedGallery.Current?.ById ?? EmptySharedAlternateArts;

    private IEnumerable<L12AlternateArtView> AlternateArtDefinitionsLocked(bool admin, bool includeInactive,
        bool requireAvailable = false)
    {
        var shared = SharedAlternateArtDefinitionsLocked(requireAvailable);
        return shared is not null ? shared.Values.Where(row => includeInactive || row.Active)
            : _officialAlternateArts.Values.Select(row => ToAlternateArtView(row, admin))
                .Concat(_data.AlternateArts.Where(row => includeInactive || row.Active).Select(row => ToAlternateArtView(row, admin)));
    }

    private static string AlternateArtSelectionUrl(L12AlternateArtView art)
        => !string.IsNullOrWhiteSpace(art.MediaAssetId) ? art.ImageUrl : $"l12-card-id:{art.CardImageId}";

    private L12AlternateArtView? FindAlternateArtLocked(string alternateArtId, bool admin = false,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null)
    {
        var shared = definitions ?? SharedAlternateArtDefinitionsLocked();
        if (shared is not null) return shared.GetValueOrDefault(alternateArtId);
        if (_officialAlternateArts.TryGetValue(alternateArtId, out var official))
            return ToAlternateArtView(official, admin);
        var custom = _data.AlternateArts.FirstOrDefault(row => row.Id == alternateArtId);
        return custom is null ? null : ToAlternateArtView(custom, admin);
    }

    private L12AlternateArtView? FindActiveAlternateArtLocked(string alternateArtId,
        IReadOnlyDictionary<string, L12AlternateArtView>? definitions = null)
    {
        var art = FindAlternateArtLocked(alternateArtId, definitions: definitions);
        return art is { Active: true } ? art : null;
    }
    private static L12AlternateArtProductView ToAlternateArtProductView(AlternateArtProductRow row)
        => new($"legacy:{row.Id}", row.Name, row.Active, row.CreatedAt, row.UpdatedAt,
            Source: "legacy", Status: row.Active ? "active" : "inactive");
    private static L12AlternateArtRarityView ToAlternateArtRarityView(AlternateArtRarityRow row)
        => new(row.Id, row.Code, row.Name, row.Active, row.CreatedAt, row.UpdatedAt);
    private static string CatalogRarityId(string code)
        => $"catalog-rarity:{Uri.EscapeDataString(code.Trim().ToLowerInvariant())}";
    private static string RemoveProductSourcePrefix(string? value, string prefix)
        => value?.StartsWith(prefix, StringComparison.Ordinal) == true ? value[prefix.Length..] : value?.Trim() ?? string.Empty;
    private static IReadOnlyList<string> NormalizeIds(IReadOnlyList<string>? values)
        => (values ?? []).Select(value => value?.Trim() ?? string.Empty).Where(value => value.Length > 0)
            .Distinct(StringComparer.Ordinal).Take(100).ToArray();

    private L12AlternateArtGrantView ToAlternateArtGrantView(AlternateArtGrantRow row)
        => ToAlternateArtGrantView(row, _data.Accounts.FirstOrDefault(account => account.Id == row.AccountId)?.Username);

    private static L12AlternateArtGrantView ToAlternateArtGrantView(AlternateArtGrantRow row, string? username)
        => new(row.Id, row.AccountId, username ?? "已删除账号",
            row.AlternateArtId, row.SourceKind, row.SourceReference, row.GrantedAt, row.RevokedAt);

    private static string AlternateArtGrantReason(AlternateArtGrantRow row)
    {
        if (!string.IsNullOrWhiteSpace(row.RecipientReason)) return row.RecipientReason.Trim();
        // 兼容升级前由后台直接派发的默认 manual 记录；自动派发的赛季／活动标识只用于审计与幂等，不能展示给玩家。
        return row.SourceKind.Equals("manual", StringComparison.OrdinalIgnoreCase)
            && !row.GrantedByAccountId.Equals("system", StringComparison.OrdinalIgnoreCase)
                ? row.SourceReference?.Trim() ?? string.Empty
                : string.Empty;
    }

    private static L12AlternateArtAwardRuleView ToAlternateArtAwardRuleView(AlternateArtAwardRuleRow row)
        => new(row.Id, row.AlternateArtId, row.Kind, row.SeasonId, row.EventId, row.MinimumTierIndex,
            row.Active, row.CreatedAt, row.UpdatedAt, row.MasterId);
}
