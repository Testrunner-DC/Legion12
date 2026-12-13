namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // No root bootstrap, credential import, shared gallery, session or network transport.
    // Use the same SQLite writer and production projections as the real admin APIs.
    private L12PlatformStore(DirectoryInfo temporary, L12Catalog catalog)
    {
        _path = Path.Combine(temporary.FullName, "samples.json");
        _databasePath = PlatformDatabasePath(_path);
        _officialCards = catalog.Cards;
        _officialDecks = catalog.PresetDecks;
        _officialCardProducts = catalog.CardProducts;
        _officialAlternateArts = catalog.OfficialAlternateArts.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        _sharedGallery = null;
        _mfaCredentialProtector = new L12UnavailableMfaCredentialProtector();
        _data = LoadTransactionalState();
        PublishCommittedSessionActivity(PrepareCommittedSessionActivity(_data, _lastCommittedSnapshot));
        EnsureOperationsState();
        var season = RequireOperationsConfig().Season;
        season.Id = AdminSampleData.Season;
        season.Name = "验收赛季";
        EnsureRankedState();
        EnsureSeasonLifecycleState();
    }

    internal static L12PlatformStore CreateSamplePlatform(string root, L12Catalog catalog, DateOnly until)
    {
        var store = new L12PlatformStore(new DirectoryInfo(root), catalog);
        store.SeedAdminSamples(catalog, AdminSampleData.Start(until, 0, 4));
        return store;
    }

    internal object SampleDecks()
    {
        lock (_gate)
        {
            // Save compacts the card lists. Count copies from the committed body,
            // checking each reference even when another deck shares its hash.
            var counts = new Dictionary<string, long>(StringComparer.Ordinal);
            long? MainCount(DeckRow deck)
            {
                try
                {
                    RequireDeckPayload(_data, deck.PayloadHash, deck.MasterId);
                    if (!counts.TryGetValue(deck.PayloadHash, out var count))
                    {
                        var payload = ReadReferencedDeckPayload(_data, deck.PayloadHash);
                        count = CountRecoveryCards(ReadRecoveryCardCounts(payload.MainJson));
                        counts.Add(deck.PayloadHash, count);
                    }
                    return count;
                }
                catch (InvalidDataException)
                {
                    // Zero is reserved for a verified empty main deck.
                    return null;
                }
            }

            return _data.Decks.Select(deck => new
            {
                deck.Name, deck.MasterId, count = MainCount(deck),
                owner = _data.Accounts.Single(a => a.Id == deck.AccountId).Username,
                published = _data.PublishedDecks.Any(d => d.OwnerId == deck.AccountId && d.Name == deck.Name)
            }).ToArray();
        }
    }

    private void SeedAdminSamples(L12Catalog catalog, DateTimeOffset at)
    {
        lock (_gate)
        {
            string[] stages = ["new", "decision", "implementation", "retest", "deploy", "closed"];
            string[] topics = ["对局详情展示", "结算顺序", "检索卡牌", "回放定位", "筛选条件", "重复反馈"];
            string[] priorities = ["low", "normal", "high", "critical"];
            var season = RequireOperationsConfig().Season;
            var art = _officialAlternateArts.Keys.Order(StringComparer.Ordinal).FirstOrDefault();
            for (var i = 0; i < 60; i++)
            {
                var id = AdminSampleData.Player(i);
                var name = AdminSampleData.Name(i);
                var date = at.AddHours(-i);
                _data.Accounts.Add(new AccountRow
                {
                    Id = id, Username = name, Role = "player", CreatedAt = date.AddDays(-90),
                    Disabled = i == 59, DisabledAt = i == 59 ? date : null,
                    DisabledReason = i == 59 ? "验收限制状态" : null,
                    MustChangeUsername = i == 58, PublicHistory = i % 2 == 0
                });
                var faction = RankedFactionIds[i % RankedFactionIds.Length];
                var tiers = FactionFor(faction).Tiers;
                _data.RankedProfiles.Add(new RankedProfileRow
                {
                    AccountId = id, SeasonId = season.Id, Faction = faction,
                    SevenValue = tiers[i % tiers.Count].Minimum + 1,
                    PlacementPlayed = _data.RankedConfig!.PlacementMatches, Wins = 8 + i, Losses = 5 + i
                });
                _data.AdminAudit.Add(new AdminAuditRow
                {
                    Id = $"sample-log-{i:00}", ActorId = "sample-staff", ActorName = "验收管理员",
                    Category = i % 2 == 0 ? "account" : "bug", Action = i % 2 == 0 ? "read" : "status",
                    Target = i % 2 == 0 ? id : $"sample-bug-{i % 24:00}", CreatedAt = date,
                    Outcome = i % 5 == 0 ? "denied" : "success", Comment = "隔离验收数据"
                });
                if (i >= 24) continue;
                var template = catalog.DeckAt(i % 6);
                var deck = new DeckRow
                {
                    Id = $"sample-deck-{i:00}", AccountId = id, MasterId = template.MasterId,
                    Name = $"[验收] {template.Name} · {i + 1:00}", CardIds = i == 23 ? [] : [.. template.CardIds],
                    MoraleIds = [.. template.MoraleIds], SpecialIds = [.. template.SpecialIds], UpdatedAt = date
                };
                _data.Decks.Add(deck);
                if (i < 12)
                    _data.PublishedDecks.Add(new PublishedDeckRow
                    {
                        Id = $"sample-public-{i:00}", PublicCode = $"FX{i:0000}", OwnerId = id,
                        Name = deck.Name, MasterId = deck.MasterId, CardIds = [.. deck.CardIds],
                        MoraleIds = [.. deck.MoraleIds], SpecialIds = [.. deck.SpecialIds], Version = 1
                    });
                var stage = i % stages.Length;
                _data.BugReports.Add(new BugRow
                {
                    Id = $"sample-bug-{i:00}", ReporterId = id, ReporterName = name,
                    Title = $"[验收] {topics[stage]} · {i + 1:00}", Description = "用于列表筛选、详情与历史记录核对。",
                    Status = stages[stage], Priority = priorities[i % 4], CreatedAt = date, UpdatedAt = date,
                    MatchId = AdminSampleData.Match(i % 8, 4), Page = "对局",
                    DuplicateOf = stage == 5 ? "sample-bug-00" : null,
                    ClosureDisposition = stage == 5 ? "duplicate" : null,
                    History = [new BugAuditRow { ActorId = id, ActorName = name, Action = "created", CreatedAt = date }]
                });
                if (art is not null)
                    _data.AlternateArtGrants.Add(new AlternateArtGrantRow
                    {
                        Id = $"sample-grant-{i:00}", AccountId = id, AlternateArtId = art,
                        GrantedByAccountId = "sample-staff", GrantedAt = date, RecipientReason = "权益验收",
                        RevokedAt = i % 3 == 0 ? date.AddMinutes(1) : null
                    });
                if (i >= 12) continue;
                _data.UsernameChangeRequests.Add(new UsernameChangeRequestRow
                {
                    Id = $"sample-name-{i:00}", AccountId = id, CurrentUsername = name,
                    RequestedUsername = $"改名验收{i + 1:00}", Reason = "审核流程验收",
                    CreatedAt = date, Status = i < 6 ? "pending" : i < 9 ? "approved" : "rejected",
                    ReviewedAt = i < 6 ? null : date.AddMinutes(1)
                });
                var opponent = AdminSampleData.Player(i * 2 + 1);
                var actor = AdminSampleData.Player(i * 2);
                var match = AdminSampleData.Match(i, 4);
                var room = AdminSampleData.Room(i, 4);
                _data.MatchDrawRequests.Add(new MatchDrawRequestRow
                {
                    Id = $"sample-draw-{i}", MatchId = match, RoomCode = room, ModeId = "tournament",
                    RequesterId = actor, RequesterName = AdminSampleData.Name(2 * i), ResponderId = opponent,
                    ResponderName = AdminSampleData.Name(2 * i + 1), Status = "rejected", Reason = "平局申请验收",
                    RequestedAt = date, ExpiresAt = date.AddSeconds(30), RespondedAt = date.AddSeconds(15)
                });
                _data.PlayerMatchReports.Add(new PlayerMatchReportRow
                {
                    Id = $"sample-report-{i}", MatchId = match, RoomCode = room, ModeId = "tournament",
                    ReporterId = actor, ReporterName = AdminSampleData.Name(2 * i), ReportedId = opponent,
                    ReportedName = AdminSampleData.Name(2 * i + 1), Description = "对局举报验收",
                    CreatedAt = date, UpdatedAt = date
                });
            }
            for (var i = 0; i < 3; i++)
            {
                var title = $"[验收] 活动公告 {i + 1}";
                _data.Articles.Add(new ArticleRow
                {
                    Id = $"sample-article-{i}", Title = title, Body = "仅供内容排版与状态验收。", Slug = $"sample-{i}",
                    CreatedAt = at, UpdatedAt = at, Revision = 2, Status = i == 0 ? "draft" : "published",
                    HasUnpublishedChanges = i != 1,
                    Published = i == 0 ? null : new ArticlePublishedRow
                    { Title = title, Body = "已发布内容", PublishedAt = at, PublishedByAccountId = "sample-staff" },
                    Revisions = [new ArticleRevisionRow
                    { Revision = 1, Title = title, Body = "第一版", Action = "create", CreatedAt = at.AddDays(-1) }]
                });
                var tour = new TournamentRow
                {
                    Id = $"sample-cup-{i}", Code = $"FXC00{i}", Name = $"[验收] 赛事 {i + 1}",
                    OrganizerAccountId = AdminSampleData.Player(56), CreatedAt = at.AddDays(-7), UpdatedAt = at,
                    RegistrationOpen = i == 0, StartAt = i == 0 ? at.AddDays(4) : at.AddHours(-1),
                    Status = i == 0 ? "registration" : i == 1 ? "running" : "completed",
                    CompletedAt = i == 2 ? at.AddMinutes(3) : null, Version = 1
                };
                var round = new TournamentRoundRow { Number = 1, StartedAt = at, Status = tour.Status };
                for (var n = 0; n < 8; n++)
                {
                    tour.Participants.Add(new TournamentParticipantRow
                    { AccountId = AdminSampleData.Player(n), Seed = n + 1, CheckedIn = i > 0,
                        Deck = new TournamentDeckSnapshotRow
                        {
                            Name = catalog.DeckAt((n + 1) / 2 % 6).Name,
                            MasterId = catalog.DeckAt((n + 1) / 2 % 6).MasterId,
                            CardIds = [.. catalog.DeckAt((n + 1) / 2 % 6).CardIds],
                            MoraleIds = [.. catalog.DeckAt((n + 1) / 2 % 6).MoraleIds],
                            SpecialIds = [.. catalog.DeckAt((n + 1) / 2 % 6).SpecialIds]
                        } });
                    if (n % 2 != 0 || i == 0) continue;
                    round.Matches.Add(new TournamentMatchRow
                    {
                        Table = 1 + n / 2, PlayerAAccountId = AdminSampleData.Player(n),
                        PlayerBAccountId = AdminSampleData.Player(n + 1), Status = tour.Status,
                        RoomCode = i == 2 ? AdminSampleData.Room(n / 2, 4) : $"FXR00{n}",
                        Result = i == 2 ? n % 4 == 0 ? "player-a" : "player-b" : null,
                        RecordedMatchId = i == 2 ? AdminSampleData.Match(n / 2, 4) : null
                    });
                }
                if (i > 0) tour.Rounds.Add(round);
                _data.Tournaments.Add(tour);
            }
            Save();
        }
    }
}
