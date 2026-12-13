using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Social.Core;

namespace Social.Web
{
    public sealed partial class ApiRouter
    {
        private void DispatchAdmin(ApiCtx ctx, string sub)
        {
            if (_web == null || !_web.IsAdminBoard)
                throw new ApiException(404, "unknown-endpoint", "Unknown endpoint");
            if (sub == "overview") { RequireMethod(ctx.Req.Method, "GET"); RequireModerator(ctx.User); HandleAdminOverview(ctx); return; }
            if (sub == "storage") { RequireMethod(ctx.Req.Method, "GET"); RequireAdmin(ctx.User); HandleAdminStorage(ctx); return; }
            if (sub == "storage/orphans/preview") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminStorageOrphanPreview(ctx); return; }
            if (sub == "storage/orphans/delete") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminStorageOrphanDelete(ctx); return; }
            if (sub == "users") { RequireMethod(ctx.Req.Method, "GET"); RequirePermission(ctx.User, Perms.Users); HandleAdminUsers(ctx); return; }
            if (sub == "badges/recalc") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminBadgesRecalc(ctx); return; }
            if (sub == "notify-test") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminNotifyTest(ctx); return; }
            if (sub == "user")
            {
                if (IsMethod(ctx.Req, "GET")) { RequireAnyPermission(ctx.User, Perms.Users, Perms.Warn); HandleAdminUserGet(ctx); return; }
                RequireMethod(ctx.Req.Method, "POST");
                RequireAdmin(ctx.User);
                HandleAdminUser(ctx);
                return;
            }
            if (sub == "reports") { RequireMethod(ctx.Req.Method, "GET"); RequirePermission(ctx.User, Perms.Reports); HandleAdminReports(ctx); return; }
            if (sub == "report") { RequireMethod(ctx.Req.Method, "POST"); RequirePermission(ctx.User, Perms.Reports); HandleAdminReport(ctx); return; }
            if (sub == "stickers") { RequireMethod(ctx.Req.Method, "GET"); RequirePermission(ctx.User, Perms.Stickers); HandleAdminStickers(ctx); return; }
            if (sub == "stickers/delete") { RequireMethod(ctx.Req.Method, "POST"); RequirePermission(ctx.User, Perms.Stickers); HandleAdminStickerDelete(ctx); return; }
            if (sub == "broadcast") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminBroadcast(ctx); return; }
            if (sub == "logs") { RequireMethod(ctx.Req.Method, "GET"); RequirePermission(ctx.User, Perms.Logs); HandleAdminLogs(ctx); return; }
            if (sub == "reload") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminReload(ctx); return; }
            if (sub == "backup") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminBackup(ctx); return; }
            if (sub == "repair") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminRepair(ctx); return; }
            if (sub == "ai") { RequireMethod(ctx.Req.Method, "GET"); RequireAdmin(ctx.User); HandleAdminAi(ctx); return; }
            if (sub == "ai/config") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminAiConfig(ctx); return; }
            if (sub == "ai/test") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminAiTest(ctx); return; }
            if (sub == "ai/step") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminAiStep(ctx); return; }
            if (sub == "ai/persona") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminAiPersona(ctx); return; }
            if (sub == "import") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminImport(ctx); return; }
            if (sub == "settings") { RequireMethod(ctx.Req.Method, "GET"); RequireAdmin(ctx.User); HandleAdminSettings(ctx); return; }
            if (sub == "settings/save") { RequireMethod(ctx.Req.Method, "POST"); RequireAdmin(ctx.User); HandleAdminSettingsSave(ctx); return; }
            if (sub == "feedback") { RequireMethod(ctx.Req.Method, "GET"); RequirePermission(ctx.User, Perms.Feedback); HandleAdminFeedback(ctx); return; }
            if (sub == "feedback/update") { RequireMethod(ctx.Req.Method, "POST"); RequirePermission(ctx.User, Perms.Feedback); HandleAdminFeedbackUpdate(ctx); return; }
            if (sub == "warn") { RequireMethod(ctx.Req.Method, "POST"); RequirePermission(ctx.User, Perms.Warn); HandleAdminWarn(ctx); return; }
            if (sub == "mute") { RequireMethod(ctx.Req.Method, "POST"); RequirePermission(ctx.User, Perms.Mute); HandleAdminMute(ctx); return; }
            throw new ApiException(404, "unknown-endpoint", "Unknown admin endpoint");
        }

        // ========================================================== overview

        /// <summary>
        /// Read-only storage audit. Answers the three questions an operator actually
        /// has: how big is each folder, what are the biggest files, and what is
        /// broken - media nothing points at, and records pointing at missing files.
        /// It never deletes: an audit that also deletes is one nobody dares run.
        /// </summary>
        private void HandleAdminStorage(ApiCtx ctx)
        {
            int top = LimitParam(ctx, 20, 100);
            StorageAudit audit = _store.AuditStorage(top);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Prop("totalBytes", audit.TotalBytes);
            b.Prop("totalFiles", audit.TotalFiles);
            b.Prop("jsonBytes", audit.JsonBytes);
            b.Prop("jsonFiles", audit.JsonFiles);
            b.Prop("orphanBytes", audit.OrphanBytes);
            b.Prop("orphanCount", audit.Orphans.Count);
            b.Prop("missingCount", audit.Missing.Count);
            // the cleanup form opens on these, so the panel does not need a
            // second call to learn its own defaults
            b.Prop("cleanupDays", _cfg.StorageCleanupDays);
            b.Prop("cleanupMax", _cfg.StorageCleanupMax);

            b.Name("folders").BeginArray();
            for (int i = 0; i < audit.Folders.Count; i++)
            {
                b.BeginObject();
                b.Prop("name", audit.Folders[i].Key);
                b.Prop("bytes", audit.Folders[i].Value);
                b.EndObject();
            }
            b.EndArray();

            b.Name("biggest").BeginArray();
            for (int i = 0; i < audit.Biggest.Count; i++)
            {
                StorageFile f = audit.Biggest[i];
                b.BeginObject();
                b.Prop("path", f.Path);
                b.Prop("bytes", f.Bytes);
                b.Prop("modified", Util.Iso(f.Modified));
                b.EndObject();
            }
            b.EndArray();

            // orphans are capped: a wiped reference table could otherwise list every
            // file on the disk, and the panel only ever shows the top of the list
            b.Name("orphans").BeginArray();
            for (int i = 0; i < audit.Orphans.Count && i < top; i++)
            {
                StorageFile f = audit.Orphans[i];
                b.BeginObject();
                b.Prop("path", f.Path);
                b.Prop("bytes", f.Bytes);
                b.Prop("modified", Util.Iso(f.Modified));
                b.EndObject();
            }
            b.EndArray();

            b.Name("missing").BeginArray();
            for (int i = 0; i < audit.Missing.Count && i < top; i++)
            {
                StorageMissing m = audit.Missing[i];
                b.BeginObject();
                b.Prop("path", m.Path);
                b.Prop("where", m.Where);
                b.EndObject();
            }
            b.EndArray();

            SendOk(ctx, b);
        }

        // ---- orphan cleanup: preview, then delete

        // The panel shows a confirm list, not a dump of the disk: the totals are
        // exact, the list is the biggest few hundred so the reply stays small.
        private const int OrphanPreviewListed = 200;

        /// <summary>
        /// Days of grace a cleanup asked for, clamped, falling back to the setting.
        /// The body is the only place it can come from, and it is a number, never a
        /// list of files - what goes is decided here, not by the browser.
        /// </summary>
        private int CleanupDays(ApiCtx ctx)
        {
            int days = Json.GetInt(ctx.Body, "olderThanDays", _cfg.StorageCleanupDays);
            if (days < 0) days = 0;
            if (days > 3650) days = 3650;
            return days;
        }

        private int CleanupMax()
        {
            int max = _cfg.StorageCleanupMax;
            if (max < 1) max = 1;
            if (max > 5000) max = 5000;
            return max;
        }

        /// <summary>
        /// Dry run of the orphan cleanup: which unreferenced files would go, how
        /// many and how many bytes. It deletes nothing, and that is the point - the
        /// operator gets to see the list before the button that acts on it exists.
        /// The age filter keeps a picture written a minute ago out of the list, so
        /// an upload whose record is not saved yet is never a candidate.
        /// </summary>
        private void HandleAdminStorageOrphanPreview(ApiCtx ctx)
        {
            int days = CleanupDays(ctx);
            int max = CleanupMax();
            StorageAudit audit = _store.AuditStorage(1);
            List<StorageFile> candidates = StorageScan.OlderThan(audit, days);

            long bytes = 0;
            for (int i = 0; i < candidates.Count; i++) bytes += candidates[i].Bytes;

            JsonBuilder b = new JsonBuilder(16384);
            b.BeginObject();
            b.Prop("olderThanDays", days);
            b.Prop("count", candidates.Count);
            b.Prop("bytes", bytes);
            b.Prop("limit", max);
            b.Prop("capped", candidates.Count > max);
            b.Prop("listed", Math.Min(candidates.Count, OrphanPreviewListed));

            b.Name("files").BeginArray();
            for (int i = 0; i < candidates.Count && i < OrphanPreviewListed; i++)
            {
                StorageFile f = candidates[i];
                b.BeginObject();
                b.Prop("path", f.Path);
                b.Prop("bytes", f.Bytes);
                b.Prop("modified", Util.Iso(f.Modified));
                b.EndObject();
            }
            b.EndArray();

            SendOk(ctx, b);
        }

        /// <summary>
        /// Deletes orphans, but only ones this request re-discovered itself: the
        /// browser's preview may be minutes old, and in that time a file could have
        /// become referenced (a draft posted, a picture attached) or a new file
        /// could have landed. So the audit runs again here and the client's list is
        /// never consulted. The per-call cap is the second guard: one click cleans
        /// a batch, it cannot empty a folder that grew for a year.
        /// </summary>
        private void HandleAdminStorageOrphanDelete(ApiCtx ctx)
        {
            int days = CleanupDays(ctx);
            int max = CleanupMax();
            StorageAudit audit = _store.AuditStorage(1);
            List<StorageFile> candidates = StorageScan.OlderThan(audit, days);

            int eligible = candidates.Count;
            int attempt = Math.Min(eligible, max);
            int deleted = 0;
            long bytes = 0;
            for (int i = 0; i < attempt; i++)
            {
                StorageFile f = candidates[i];
                // MediaStore owns the path check; this list came from a walk of the
                // folder, but a folder is not something a web request may trust
                if (!_media.TryDelete("/media/" + f.Path)) continue;
                deleted++;
                bytes += f.Bytes;
            }

            int remaining = eligible - deleted;
            if (deleted > 0)
                Log.Warn("STORAGE", "@" + ctx.User.Username + " deleted " + deleted + " orphan file(s), " +
                         MediaStore.HumanSize(bytes) + " older than " + days + " day(s)" +
                         (remaining > 0 ? "; " + remaining + " left for the next batch" : ""));

            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("deleted", deleted);
            b.Prop("bytes", bytes);
            b.Prop("olderThanDays", days);
            b.Prop("eligible", eligible);
            b.Prop("limit", max);
            b.Prop("capped", eligible > max);
            b.Prop("remaining", remaining);
            SendOk(ctx, b);
        }

        private void HandleAdminOverview(ApiCtx ctx)
        {            int online = _store.CountOnline(_cfg.OnlineWindowSec);
            _stats.NotePeak(online);
            List<User> recent = _store.RecentUsers(8);
            List<KeyValuePair<User, int>> top = _store.TopUsers(5);
            List<Report> openReports = _store.Reports("open", 20);
            List<LogEntry> logs = Log.Tail(0, 40, null, null);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("counts").BeginObject()
                .Prop("users", _store.CountUsers())
                .Prop("online", online)
                .Prop("posts", _store.CountAllPosts())
                .Prop("comments", _store.CountAllComments())
                .Prop("likes", _store.CountAllLikes())
                .Prop("messages", _store.CountAllMessages())
                .Prop("groups", _store.CountGroups())
                .Prop("sessions", _sessions.Count)
                .Prop("openReports", openReports.Count)
                .Prop("newFeedback", _store.CountNewFeedback())
                .EndObject();
            b.Prop("storageBytes", _store.TotalStorageBytes());
            b.Prop("storageReadOnly", _store.IsReadOnly);
            b.Prop("saveError", _store.SaveError);
            b.Prop("lastSave", _store.LastSaveUtc == DateTime.MinValue ? "" : Util.Iso(_store.LastSaveUtc));
            b.Prop("uptimeSec", (long)(DateTime.UtcNow - StartedUtc).TotalSeconds);
            b.Prop("peakOnline", _stats.PeakOnline);
            b.Prop("visitsToday", _stats.ViewsToday());
            b.Prop("uniqueToday", _stats.UniqueToday());
            b.Prop("apiRequests", _stats.ApiRequests);
            b.Prop("apiErrors", _stats.ApiErrors);
            b.Prop("activeWaits", ActiveWaits);
            int workerFree, ioFree;
            ThreadPool.GetAvailableThreads(out workerFree, out ioFree);
            b.Prop("threadsFree", workerFree);
            b.Prop("memoryMB", GC.GetTotalMemory(false) / (1024 * 1024));

            b.Name("recentUsers").BeginArray();
            for (int i = 0; i < recent.Count; i++) b.Raw(AdminUserJson(recent[i], ctx.User));
            b.EndArray();
            b.Name("topUsers").BeginArray();
            for (int i = 0; i < top.Count; i++)
            {
                b.BeginObject();
                b.Name("user").Raw(UserSummary(top[i].Key));
                b.Prop("posts", top[i].Value);
                b.EndObject();
            }
            b.EndArray();
            b.Name("reports").BeginArray();
            for (int i = 0; i < openReports.Count && i < 10; i++) b.Raw(ReportJson(openReports[i]));
            b.EndArray();
            b.Name("logs").BeginArray();
            for (int i = 0; i < logs.Count; i++) b.Raw(LogJson(logs[i]));
            b.EndArray();

            b.Name("config").BeginObject()
                .Prop("siteName", _cfg.SiteName)
                .Prop("port", _cfg.Port)
                .Prop("bind", _cfg.Bind)
                .Prop("publicBasePath", _cfg.PublicBasePath)
                .Prop("registration", _cfg.Registration)
                .Prop("inviteOnly", _cfg.InviteOnly)
                .Prop("encryptApi", _cfg.EncryptApi)
                .Prop("kdfIterations", _cfg.KdfIterations)
                .Prop("requireCaptcha", _cfg.RequireCaptcha)
                .Prop("logLevel", _cfg.LogLevel.ToString())
                .Prop("dataDir", _cfg.DataDir)
                .Prop("webRoot", _cfg.WebRoot)
                .Prop("backupKeep", _cfg.BackupKeep)
                .EndObject();
            SendOk(ctx, b);
        }

        private string AdminUserJson(User u, User viewer)
        {
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Prop("id", u.Id);
            b.Prop("username", u.Username);
            b.Prop("displayName", u.DisplayName);
            b.Prop("avatar", u.Avatar);
            b.Prop("role", u.Role);
            b.Prop("email", u.Email);
            b.Prop("ipHash", u.IpHash);
            b.Prop("created", Util.Iso(u.Created));
            b.Prop("lastSeen", Util.Iso(u.LastSeen));
            b.Prop("lastLogin", Util.Iso(u.LastLogin));
            b.Prop("loginCount", u.LoginCount);
            b.Prop("banned", u.Banned);
            b.Prop("banReason", u.BanReason);
            b.Prop("bannedUntil", u.BannedUntil == DateTime.MinValue ? "" : Util.Iso(u.BannedUntil));
            b.Prop("warnings", u.Warnings);
            b.Prop("badges", u.Badges);
            b.Prop("persona", u.Persona);
            b.Prop("mood", u.Mood);
            b.Prop("deleted", u.Deleted);
            b.Prop("posts", _store.CountPosts(u.Id));
            b.Prop("friends", _store.CountFriends(u.Id));
            b.Prop("isSelf", viewer != null && viewer.Id == u.Id);
            b.Prop("canGames", u.CanGames || u.IsAdmin || Perms.Has(u, Perms.Games));
            // the granular set, expanded, so the panel needs no second request
            List<string> perms = Perms.Effective(u);
            b.Name("perms").BeginArray();
            for (int i = 0; i < perms.Count; i++) b.Str(perms[i]);
            b.EndArray();
            b.Prop("permsExplicit", !string.IsNullOrEmpty(u.Perms));
            b.Prop("mutedUntil", u.MutedUntil == DateTime.MinValue ? "" : Util.Iso(u.MutedUntil));
            b.Prop("muteReason", u.MuteReason);
            b.EndObject();
            return b.ToString();
        }

        // ============================================================= users

        private void HandleAdminNotifyTest(ApiCtx ctx)
        {
            Notification n = _store.Notify(ctx.User.Id, 0, "system",
                "test notification — live delivery is working", "#/notifications");
            Log.Info("ADMIN", "@" + ctx.User.Username + " sent a test notification to self");
            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("id", n == null ? 0 : n.Id);
            SendOk(ctx, b);
        }

        private void HandleAdminBadgesRecalc(ApiCtx ctx)
        {
            List<User> users = _store.AllUsers();
            int granted = 0;
            for (int i = 0; i < users.Count; i++)
            {
                if (users[i].Deleted) continue;
                List<string> added = Badges.Apply(_store, users[i]);
                if (added.Count > 0)
                {
                    _store.MarkUserDirty(users[i]);
                    granted += added.Count;
                }
            }
            Log.Info("ADMIN", "@" + ctx.User.Username + " recalculated badges, granted " + granted);
            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("granted", granted);
            b.Prop("users", users.Count);
            SendOk(ctx, b);
        }

        private void HandleAdminUsers(ApiCtx ctx)
        {
            string q = GetQuery(ctx.Query, "q");
            // the filter is applied server-side, so paging stays correct: filtering
            // 40 rows in the browser would show 3 results and claim there are no more
            string filter = (GetQuery(ctx.Query, "filter") ?? "").Trim().ToLowerInvariant();
            int limit = LimitParam(ctx, 40, 100);
            int offset = 0;
            string off = GetQuery(ctx.Query, "offset");
            if (!string.IsNullOrEmpty(off)) int.TryParse(off, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset);

            List<User> users = string.IsNullOrEmpty(q) ? _store.AllUsers() : _store.SearchUsers(q, 500);
            users.Sort(delegate(User x, User y) { return y.Id.CompareTo(x.Id); });

            if (filter.Length > 0)
            {
                List<User> kept = new List<User>();
                for (int i = 0; i < users.Count; i++)
                {
                    User u = users[i];
                    bool ok;
                    switch (filter)
                    {
                        case "banned": ok = u.Banned; break;
                        case "staff": ok = u.Role == "admin" || u.Role == "moderator"; break;
                        case "online": ok = _store.IsOnline(u.Id, _cfg.OnlineWindowSec); break;
                        case "deleted": ok = u.Deleted; break;
                        default: ok = true; break;
                    }
                    if (ok) kept.Add(u);
                }
                users = kept;
            }

            int total = users.Count;
            if (offset > 0 && offset < users.Count) users.RemoveRange(0, offset);
            else if (offset >= users.Count) users.Clear();
            if (users.Count > limit) users.RemoveRange(limit, users.Count - limit);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("users").BeginArray();
            for (int i = 0; i < users.Count; i++) b.Raw(AdminUserJson(users[i], ctx.User));
            b.EndArray();
            b.Prop("total", total);
            b.Prop("offset", offset);
            b.Prop("filter", filter);
            b.Prop("hasMore", offset + users.Count < total);
            SendOk(ctx, b);
        }

        private void HandleAdminUserGet(ApiCtx ctx)
        {
            long id = LongQuery(ctx, "id");
            if (id <= 0) throw new ApiException(400, "bad-id", "Missing user id");
            User target = _store.FindUser(id);
            if (target == null) throw new ApiException(404, "no-user", "User not found");

            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Name("user").Raw(AdminUserJson(target, ctx.User));
            b.Prop("sessions", _sessions.CountForUser(target.Id));
            b.Prop("bookmarks", _store.CountBookmarks(target.Id));
            b.Prop("canAdmin", ctx.User.Role == "admin");
            b.Prop("isSelf", target.Id == ctx.User.Id);
            b.Prop("admins", _store.CountAdmins());
            b.Prop("allowRoleChange", _cfg.AllowRoleChange);
            b.Prop("allowSelfDemote", _cfg.AllowSelfDemote);
            b.Prop("allowSelfDelete", _cfg.AllowSelfDelete);
            b.Prop("protectLastAdmin", _cfg.ProtectLastAdmin);
            SendOk(ctx, b);
        }

        private void HandleAdminUser(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string action = BodyStr(ctx, "action", "").Trim().ToLowerInvariant();
            User target = _store.FindUser(id);
            if (target == null) throw new ApiException(404, "no-user", "User not found");

            if (action == "ban")
            {
                if (target.Id == ctx.User.Id) throw new ApiException(400, "self", "You cannot ban yourself");
                if (target.Role == "admin" && _store.CountAdmins() <= 1)
                    throw new ApiException(400, "last-admin", "Cannot ban the last administrator");
                int days = Json.GetInt(ctx.Body, "days", 7);
                if (days < 0) days = 0;
                DateTime until = days == 0 ? DateTime.MinValue : DateTime.UtcNow.AddDays(days);
                string reason = Util.SingleLine(BodyStr(ctx, "reason", ""), 300);
                _store.SetBanned(target.Id, true, reason, until);
                _sessions.RemoveForUser(target.Id, null);
                Log.Warn("ADMIN", "@" + ctx.User.Username + " banned @" + target.Username + " (" + days + "d): " + reason);
            }
            else if (action == "unban")
            {
                _store.SetBanned(target.Id, false, "", DateTime.MinValue);
                Log.Info("ADMIN", "@" + ctx.User.Username + " unbanned @" + target.Username);
            }
            else if (action == "role")
            {
                if (!_cfg.AllowRoleChange)
                    throw new ApiException(403, "role-locked", "Role changes are disabled in the configuration");

                string role = BodyStr(ctx, "role", "").Trim().ToLowerInvariant();
                if (role != "user" && role != "moderator" && role != "admin")
                    throw new ApiException(400, "bad-role", "Unknown role");

                if (target.Id == ctx.User.Id && role != "admin" && !_cfg.AllowSelfDemote)
                    throw new ApiException(400, "self-demote", "You cannot remove your own administrator rights");

                if (target.Role == "admin" && role != "admin" && _cfg.ProtectLastAdmin && _store.CountAdmins() <= 1)
                    throw new ApiException(400, "last-admin", "Cannot demote the last administrator");

                string before = target.Role;
                _store.SetRole(target.Id, role);
                _store.MarkUserDirty(target);

                if (before != role)
                {
                    _store.Notify(target.Id, ctx.User.Id, "admin",
                        "your role changed: " + before + " -> " + role, "#/notifications");
                    // a demoted administrator must not keep a live admin session
                    if (before == "admin" && role != "admin") _sessions.RemoveForUser(target.Id, null);
                }
                Log.Info("ADMIN", "@" + ctx.User.Username + " set role of @" + target.Username + " to " + role);
            }
            else if (action == "grant-admin")
            {
                if (!_cfg.AllowRoleChange)
                    throw new ApiException(403, "role-locked", "Role changes are disabled in the configuration");
                _store.SetRole(target.Id, "admin");
                _store.Notify(target.Id, ctx.User.Id, "admin", "you are now an administrator", "#/notifications");
                Log.Info("ADMIN", "@" + ctx.User.Username + " granted admin to @" + target.Username);
            }
            else if (action == "revoke-admin")
            {
                if (!_cfg.AllowRoleChange)
                    throw new ApiException(403, "role-locked", "Role changes are disabled in the configuration");
                if (target.Id == ctx.User.Id && !_cfg.AllowSelfDemote)
                    throw new ApiException(400, "self-demote", "You cannot remove your own administrator rights");
                if (_cfg.ProtectLastAdmin && target.Role == "admin" && _store.CountAdmins() <= 1)
                    throw new ApiException(400, "last-admin", "Cannot demote the last administrator");
                _store.SetRole(target.Id, "user");
                _sessions.RemoveForUser(target.Id, null);
                _store.Notify(target.Id, ctx.User.Id, "admin", "your administrator rights were removed", "#/notifications");
                Log.Warn("ADMIN", "@" + ctx.User.Username + " revoked admin from @" + target.Username);
            }
            else if (action == "grant-mod")
            {
                if (!_cfg.AllowRoleChange)
                    throw new ApiException(403, "role-locked", "Role changes are disabled in the configuration");
                _store.SetRole(target.Id, "moderator");
                Log.Info("ADMIN", "@" + ctx.User.Username + " granted moderator to @" + target.Username);
            }
            else if (action == "badge")
            {
                string badge = BodyStr(ctx, "badge", "").Trim().ToLowerInvariant();
                if (!Badges.Known(badge)) throw new ApiException(400, "bad-badge", "Unknown badge");
                bool on = BodyBool(ctx, "on", true);
                bool changed = on ? Badges.Grant(target, badge) : Badges.Revoke(target, badge);
                if (changed)
                {
                    _store.MarkUserDirty(target);
                    _store.Notify(target.Id, ctx.User.Id, "badge",
                        (on ? "was given the \"" : "lost the \"") + badge + "\" badge",
                        "#/profile/" + target.Id);
                    Log.Info("ADMIN", "@" + ctx.User.Username + (on ? " granted " : " revoked ") +
                             "badge " + badge + " for @" + target.Username);
                }
            }
            else if (action == "vip")
            {
                // cosmetic only: a golden label, nothing more (the old VK joke)
                bool on = BodyBool(ctx, "on", true);
                target.Vip = on;
                _store.MarkUserDirty(target);
                _store.Notify(target.Id, ctx.User.Id, "admin",
                    on ? "gave you the VIP label" : "took away your VIP label", "#/profile/" + target.Id);
                Log.Info("ADMIN", "@" + ctx.User.Username + (on ? " granted" : " revoked") +
                         " VIP for @" + target.Username);
            }
            else if (action == "allow-games")
            {
                // SWF uploads are a privilege: an admin hands it out per account.
                bool on = BodyBool(ctx, "on", true);
                target.CanGames = on;
                _store.MarkUserDirty(target);
                _store.Notify(target.Id, ctx.User.Id, "admin",
                    on ? "allowed you to upload Flash games" : "took away your Flash game uploads",
                    "#/games");
                Log.Info("ADMIN", "@" + ctx.User.Username + (on ? " allowed" : " forbade") +
                         " game uploads for @" + target.Username);
            }
            else if (action == "delete")
            {
                if (target.Id == ctx.User.Id && !_cfg.AllowSelfDelete) throw new ApiException(400, "self", "You cannot delete yourself");
                if (target.Role == "admin" && _cfg.ProtectLastAdmin && _store.CountAdmins() <= 1)
                    throw new ApiException(400, "last-admin", "Cannot delete the last administrator");
                _store.SoftDeleteUser(target.Id);
                _sessions.RemoveForUser(target.Id, null);
                Log.Warn("ADMIN", "@" + ctx.User.Username + " soft-deleted @" + target.Username);
            }
            else if (action == "purge")
            {
                if (target.Id == ctx.User.Id && !_cfg.AllowSelfDelete) throw new ApiException(400, "self", "You cannot delete yourself");
                if (target.Role == "admin" && _cfg.ProtectLastAdmin && _store.CountAdmins() <= 1)
                    throw new ApiException(400, "last-admin", "Cannot delete the last administrator");
                string gone = "@" + target.Username;
                // the files the records own, collected before the records are gone;
                // a purge that leaves a hundred pictures on disk is not a purge
                List<string> files = _store.MediaFilesOf(target.Id);
                int records = _store.HardDeleteUser(target.Id);
                _sessions.RemoveForUser(target.Id, null);
                for (int i = 0; i < files.Count; i++) _media.Delete(files[i]);
                Log.Warn("ADMIN", "@" + ctx.User.Username + " purged " + gone + " (" + records +
                         " records, " + files.Count + " files)");
                JsonBuilder p = new JsonBuilder(256);
                p.BeginObject();
                p.Prop("deleted", true);
                p.Prop("records", records);
                SendOk(ctx, p);
                return;
            }
            else if (action == "edit")
            {
                // Validate everything into locals first, then assign in one go. The
                // old version wrote displayName and status, then threw on a bad e-mail
                // - leaving memory changed, the file unchanged, and the editor showing
                // a name that would vanish on the next restart.
                string newName = null, newStatus = null, newEmail = null;
                string newPersona = null, newMood = null, newPrivacy = null;
                bool? newHideOnline = null;

                if (ctx.Body.ContainsKey("displayName"))
                    newName = Util.DisplayName(BodyStr(ctx, "displayName", ""), target.Username, _cfg.MaxNameLength);
                if (ctx.Body.ContainsKey("status"))
                    newStatus = Util.SingleLine(BodyStr(ctx, "status", ""), _cfg.MaxStatusLength);
                if (ctx.Body.ContainsKey("email"))
                {
                    string email = BodyStr(ctx, "email", "").Trim();
                    if (email.Length > 0 && !Util.IsValidEmail(email))
                        throw new ApiException(400, "bad-email", "Bad email address");
                    newEmail = Util.SingleLine(email, 160);
                }
                if (ctx.Body.ContainsKey("persona"))
                {
                    string persona = BodyStr(ctx, "persona", "").Trim().ToLowerInvariant();
                    if (persona.Length > 0)
                    {
                        bool known = false;
                        for (int i = 0; i < AiEngine.Personas.Length; i++) if (AiEngine.Personas[i] == persona) known = true;
                        if (!known) throw new ApiException(400, "bad-persona", "Unknown persona");
                    }
                    newPersona = persona;
                }
                if (ctx.Body.ContainsKey("mood"))
                {
                    string mood = BodyStr(ctx, "mood", "").Trim().ToLowerInvariant();
                    if (mood != "" && mood != "happy" && mood != "sad" && mood != "neutral")
                        throw new ApiException(400, "bad-mood", "Unknown mood");
                    newMood = mood;
                }
                if (ctx.Body.ContainsKey("hideOnline"))
                    newHideOnline = Json.GetBool(ctx.Body, "hideOnline", target.HideOnline);
                if (ctx.Body.ContainsKey("privacy"))
                {
                    string p = BodyStr(ctx, "privacy", "").Trim().ToLowerInvariant();
                    if (p == "public" || p == "friends" || p == "private") newPrivacy = p;
                }

                if (newName != null) target.DisplayName = newName;
                if (newStatus != null) target.Status = newStatus;
                if (newEmail != null) target.Email = newEmail;
                if (newPersona != null) target.Persona = newPersona;
                if (newMood != null) target.Mood = newMood;
                if (newHideOnline != null) target.HideOnline = newHideOnline.Value;
                if (newPrivacy != null) target.Privacy = newPrivacy;
                _store.MarkUserDirty(target);
                Log.Info("ADMIN", "@" + ctx.User.Username + " edited @" + target.Username);
            }
            else if (action == "reset")
            {
                string recovery = Crypto.NewRecoveryCode();
                _store.SetRecovery(target, recovery);
                _sessions.RemoveForUser(target.Id, null);
                JsonBuilder r = new JsonBuilder(256);
                r.BeginObject();
                r.Prop("recoveryCode", recovery);
                SendOk(ctx, r);
                Log.Warn("ADMIN", "@" + ctx.User.Username + " reset recovery code for @" + target.Username);
                return;
            }
            else if (action == "perms")
            {
                if (!_cfg.AllowRoleChange)
                    throw new ApiException(403, "role-locked", "Role changes are disabled in the configuration");
                List<object> list = Json.Get(ctx.Body, "perms") as List<object>;
                List<string> flags = new List<string>();
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        string flag = Convert.ToString(list[i], CultureInfo.InvariantCulture).Trim().ToLowerInvariant();
                        if (Perms.Known(flag) && !flags.Contains(flag)) flags.Add(flag);
                    }
                }
                _store.SetPerms(target.Id, Perms.Serialize(flags));
                _store.MarkUserDirty(target);
                _store.Notify(target.Id, ctx.User.Id, "admin",
                    flags.Count == 0
                        ? "your moderator rights were reset to the full set"
                        : "your moderator rights: " + Perms.Serialize(flags),
                    "#/notifications");
                Log.Info("ADMIN", "@" + ctx.User.Username + " set rights of @" + target.Username +
                         " to [" + Perms.Serialize(flags) + "]");
            }
            else if (action == "warn")
            {
                WarnUser(ctx, target);
            }
            else throw new ApiException(400, "bad-action", "Unknown user action");

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("user").Raw(AdminUserJson(target, ctx.User));
            SendOk(ctx, b);
        }

        // ====================================================== warn and mute

        /// <summary>
        /// The "warn" tool, shared by the full user editor and the janitor
        /// endpoint. A warning is a counter plus a notification, nothing more.
        /// </summary>
        private void WarnUser(ApiCtx ctx, User target)
        {
            string note = Util.SingleLine(BodyStr(ctx, "reason", ""), 300);
            target.Warnings++;
            _store.MarkUserDirty(target);
            _store.Notify(target.Id, ctx.User.Id, "admin",
                "warning: " + (note.Length == 0 ? "a moderator warned you" : note), "#/notifications");
            Log.Info("ADMIN", "@" + ctx.User.Username + " warned @" + target.Username + " (" + target.Warnings + ")");
        }

        private void HandleAdminWarn(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            User target = _store.FindUser(id);
            if (target == null) throw new ApiException(404, "no-user", "User not found");
            if (target.Id == ctx.User.Id) throw new ApiException(400, "self", "You cannot warn yourself");
            if (target.Role == "admin" && ctx.User.Role != "admin")
                throw new ApiException(403, "forbidden", "You cannot warn an administrator");
            WarnUser(ctx, target);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("user").Raw(AdminUserJson(target, ctx.User));
            SendOk(ctx, b);
        }

        /// <summary>
        /// Chat mute. Hours 0 lifts it; anything else silences messages until then.
        /// Posting and commenting are untouched — a ban is the tool for those.
        /// </summary>
        private void HandleAdminMute(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            User target = _store.FindUser(id);
            if (target == null) throw new ApiException(404, "no-user", "User not found");
            if (target.Id == ctx.User.Id) throw new ApiException(400, "self", "You cannot mute yourself");
            if (target.Role == "admin" && ctx.User.Role != "admin")
                throw new ApiException(403, "forbidden", "You cannot mute an administrator");

            int hours = Json.GetInt(ctx.Body, "hours", 1);
            if (hours < 0) hours = 0;
            if (hours > 720) hours = 720;
            string reason = Util.SingleLine(BodyStr(ctx, "reason", ""), 300);
            DateTime until = hours == 0 ? DateTime.MinValue : DateTime.UtcNow.AddHours(hours);
            _store.SetMuted(target.Id, until, reason);
            _store.Notify(target.Id, ctx.User.Id, "admin",
                hours == 0 ? "your chat mute was lifted"
                           : "you are muted in chat for " + hours + "h" + (reason.Length == 0 ? "" : ": " + reason),
                "#/notifications");
            Log.Warn("ADMIN", "@" + ctx.User.Username + (hours == 0 ? " unmuted " : " muted ") +
                     "@" + target.Username + (hours == 0 ? "" : " for " + hours + "h") +
                     (reason.Length == 0 ? "" : ": " + reason));

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("user").Raw(AdminUserJson(target, ctx.User));
            SendOk(ctx, b);
        }

        // =========================================================== reports

        private void HandleAdminReports(ApiCtx ctx)
        {
            string status = GetQuery(ctx.Query, "status");
            if (status == null) status = "open";
            List<Report> reports = _store.Reports(status, 100);
            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("reports").BeginArray();
            for (int i = 0; i < reports.Count; i++) b.Raw(ReportJson(reports[i]));
            b.EndArray();
            SendOk(ctx, b);
        }

        private string ReportJson(Report r)
        {
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("id", r.Id);
            b.Prop("type", r.Type);
            b.Prop("target", r.Target);
            b.Prop("reason", r.Reason);
            b.Prop("status", r.Status);
            b.Prop("note", r.Note);
            b.Prop("created", Util.Iso(r.Created));
            b.Name("reporter").Raw(UserSummary(_store.FindUser(r.Reporter)));
            b.Prop("handledBy", r.HandledBy);
            b.Prop("handledAt", r.HandledAt == DateTime.MinValue ? "" : Util.Iso(r.HandledAt));
            if (r.Type == "post")
            {
                Post p = _store.FindPost(r.Target);
                if (p != null) b.Name("post").Raw(PostView(p, null));
            }
            else if (r.Type == "user")
            {
                User u = _store.FindUser(r.Target);
                if (u != null) b.Name("user").Raw(UserSummary(u));
            }
            else if (r.Type == "sticker")
            {
                // the pack may already be gone (a second report on a removed pack),
                // in which case the queue says so instead of rendering a blank row
                StickerPackRec p = _store.FindStickerPack(r.Target);
                if (p != null)
                {
                    b.Name("stickerPack").BeginObject();
                    b.Prop("id", "u" + p.Id.ToString(CultureInfo.InvariantCulture));
                    b.Prop("name", p.Name);
                    b.Prop("shared", p.Shared);
                    b.Prop("owner", p.Owner);
                    b.Prop("count", _store.CountStickers(p.Id));
                    b.Name("preview").BeginArray();
                    List<StickerRec> list = _store.StickersOf(p.Id);
                    for (int i = 0; i < list.Count && i < 6; i++) b.Str(list[i].File);
                    b.EndArray();
                    b.EndObject();
                }
            }
            b.EndObject();
            return b.ToString();
        }

        /// <summary>
        /// The moderation view of uploaded sticker packs: every pack, private ones
        /// included, with a preview strip and the owner. Built-in packs are not here
        /// because they ship with the site and cannot be edited from the browser.
        /// </summary>
        private void HandleAdminStickers(ApiCtx ctx)
        {
            string q = GetQuery(ctx.Query, "q");
            int limit = LimitParam(ctx, 30, 100);
            long before = 0;
            string bq = GetQuery(ctx.Query, "before");
            if (!string.IsNullOrEmpty(bq)) long.TryParse(bq, NumberStyles.Integer, CultureInfo.InvariantCulture, out before);

            bool hasMore;
            int total;
            List<StickerPackRec> packs = _store.AllStickerPacks(before, limit, q, out hasMore, out total);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("packs").BeginArray();
            for (int i = 0; i < packs.Count; i++)
            {
                StickerPackRec p = packs[i];
                b.BeginObject();
                b.Prop("id", "u" + p.Id.ToString(CultureInfo.InvariantCulture));
                b.Prop("name", p.Name);
                b.Prop("shared", p.Shared);
                b.Prop("created", Util.Iso(p.Created));
                b.Prop("count", _store.CountStickers(p.Id));
                b.Prop("reports", _store.ReportsFor("sticker", p.Id).Count);
                b.Name("owner").Raw(UserSummary(_store.FindUser(p.Owner)));
                b.Name("preview").BeginArray();
                List<StickerRec> list = _store.StickersOf(p.Id);
                for (int k = 0; k < list.Count && k < 8; k++) b.Str(list[k].File);
                b.EndArray();
                b.EndObject();
            }
            b.EndArray();
            b.Prop("total", total);
            b.Prop("hasMore", hasMore);
            b.Prop("next", packs.Count == 0 ? 0 : packs[packs.Count - 1].Id);
            SendOk(ctx, b);
        }

        private void HandleAdminStickerDelete(ApiCtx ctx)
        {
            long id = ParsePackId(BodyStr(ctx, "id", ""));
            if (id <= 0) throw new ApiException(400, "bad-pack", "Unknown pack");
            StickerPackRec pack = _store.FindStickerPack(id);
            if (pack == null) throw new ApiException(404, "no-pack", "That pack is already gone");

            string name = pack.Name;
            long owner = pack.Owner;
            List<string> files = new List<string>();
            if (!_store.DeleteStickerPackAsStaff(id, files))
                throw new ApiException(404, "no-pack", "That pack is already gone");
            for (int i = 0; i < files.Count; i++) _media.Delete(files[i]);

            // one pack can carry several reports; deleting it answers all of them
            string reason = Util.SingleLine(BodyStr(ctx, "reason", ""), 200);
            int closed = _store.CloseReportsFor("sticker", id,
                ctx.User.Id, reason.Length > 0 ? reason : "pack removed by staff");

            // tell the owner, unless they did it themselves
            if (owner != ctx.User.Id && owner > 0)
            {
                User target = _store.FindUser(owner);
                if (target != null)
                    _store.Notify(owner, ctx.User.Id, "admin",
                        "removed your sticker pack \"" + name + "\"" +
                        (reason.Length > 0 ? ": " + reason : ""), "#/settings");
            }
            Log.Warn("ADMIN", "@" + ctx.User.Username + " deleted sticker pack #" + id + " (\"" + name + "\")");

            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("deleted", true);
            b.Prop("files", files.Count);
            b.Prop("closedReports", closed);
            SendOk(ctx, b);
        }

        private void HandleAdminReport(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string note = Util.SingleLine(BodyStr(ctx, "note", ""), 500);
            if (!_store.CloseReport(id, ctx.User.Id, note)) throw new ApiException(404, "no-report", "Report not found");
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        // ========================================================== feedback

        private void HandleAdminFeedback(ApiCtx ctx)
        {
            string status = GetQuery(ctx.Query, "status");
            if (status == null) status = "";
            List<Feedback> list = _store.FeedbackList(status, 200);

            JsonBuilder b = new JsonBuilder(16384);
            b.BeginObject();
            b.Name("items").BeginArray();
            for (int i = 0; i < list.Count; i++)
            {
                Feedback f = list[i];
                b.BeginObject()
                    .Prop("id", f.Id)
                    .Prop("kind", f.Kind)
                    .Prop("message", f.Message)
                    .Prop("contact", f.Contact)
                    .Prop("page", f.Page)
                    .Prop("app", f.App)
                    .Prop("created", Util.Iso(f.Created))
                    .Prop("status", f.Status)
                    .Prop("note", f.Note)
                    .Prop("handledBy", f.HandledBy)
                    .Prop("handledAt", f.HandledAt == DateTime.MinValue ? "" : Util.Iso(f.HandledAt))
                    .EndObject();
            }
            b.EndArray();
            b.Prop("newCount", _store.CountNewFeedback());
            SendOk(ctx, b);
        }

        private void HandleAdminFeedbackUpdate(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string action = BodyStr(ctx, "action", "status").Trim().ToLowerInvariant();

            if (action == "delete")
            {
                if (!_store.DeleteFeedback(id)) throw new ApiException(404, "no-feedback", "Not found");
                Log.Warn("ADMIN", "@" + ctx.User.Username + " deleted feedback #" + id);
                JsonBuilder ok = new JsonBuilder(64);
                ok.BeginObject();
                SendOk(ctx, ok);
                return;
            }

            string status = BodyStr(ctx, "status", "").Trim().ToLowerInvariant();
            if (status != "" && status != "new" && status != "read" && status != "closed")
                throw new ApiException(400, "bad-status", "Unknown status");
            string note = BodyStr(ctx, "note", null);
            if (note != null) note = Util.CleanText(note, 1000);

            if (!_store.UpdateFeedback(id, status, note, ctx.User.Id))
                throw new ApiException(404, "no-feedback", "Not found");

            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        // ========================================================= broadcast

        private void HandleAdminBroadcast(ApiCtx ctx)
        {
            string text = Util.CleanText(BodyStr(ctx, "text", ""), 500);
            if (text.Length == 0) throw new ApiException(400, "empty", "Write something first");
            int n = _store.Broadcast(text, ctx.User.Id);
            Log.Info("ADMIN", "@" + ctx.User.Username + " broadcast to " + n + " users");
            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("delivered", n);
            SendOk(ctx, b);
        }

        // ============================================================== logs

        private void HandleAdminLogs(ApiCtx ctx)
        {
            long since = LongQuery(ctx, "since");
            int limit = LimitParam(ctx, 100, 500);
            string level = GetQuery(ctx.Query, "level");
            string category = GetQuery(ctx.Query, "category");
            LogLevel? min = null;
            if (!string.IsNullOrEmpty(level))
            {
                level = level.ToLowerInvariant();
                if (level == "error") min = LogLevel.Error;
                else if (level == "warn") min = LogLevel.Warn;
                else if (level == "info") min = LogLevel.Info;
                else if (level == "debug") min = LogLevel.Debug;
                else if (level == "verbose") min = LogLevel.Verbose;
            }
            List<LogEntry> entries = Log.Tail(since, limit, min, category);
            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("entries").BeginArray();
            for (int i = 0; i < entries.Count; i++) b.Raw(LogJson(entries[i]));
            b.EndArray();
            b.Prop("lastSeq", Log.LastSeq);
            SendOk(ctx, b);
        }

        private string LogJson(LogEntry e)
        {
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("seq", e.Seq);
            b.Prop("time", Util.Iso(e.Utc));
            b.Prop("level", Log.LevelLetter(e.Level));
            b.Prop("category", e.Category);
            b.Prop("message", e.Message);
            b.EndObject();
            return b.ToString();
        }

        // ==================================================== maintenance

        private void HandleAdminReload(ApiCtx ctx)
        {
            _cfg.Reload();
            Log.Configure(_cfg);
            Log.Info("ADMIN", "@" + ctx.User.Username + " reloaded config.ini");
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("warnings").BeginArray();
            for (int i = 0; i < _cfg.Warnings.Count; i++) b.Str(_cfg.Warnings[i]);
            b.EndArray();
            b.Prop("note", "Port, bind and web root changes need a restart.");
            SendOk(ctx, b);
        }

        private void HandleAdminBackup(ApiCtx ctx)
        {
            string dir = _store.CreateBackup();
            Log.Info("ADMIN", "@" + ctx.User.Username + " created backup " + dir);
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("path", dir);
            SendOk(ctx, b);
        }

        private void HandleAdminRepair(ApiCtx ctx)
        {
            _store.ResetReadOnly();
            _store.SaveNow();
            Log.Warn("ADMIN", "@" + ctx.User.Username + " forced a storage repair");
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("readOnly", _store.IsReadOnly);
            b.Prop("saveError", _store.SaveError);
            b.Prop("lastSave", _store.LastSaveUtc == DateTime.MinValue ? "" : Util.Iso(_store.LastSaveUtc));
            SendOk(ctx, b);
        }
    }
}
