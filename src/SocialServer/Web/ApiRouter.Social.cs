using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Social.Core;

namespace Social.Web
{
    public sealed partial class ApiRouter
    {
        // ================================================================ me

        private void HandleMe(ApiCtx ctx)
        {
            if (ctx.Session != null && ctx.Session.IsGuest)
            {
                JsonBuilder gb = new JsonBuilder(2048);
                gb.BeginObject();
                gb.Name("me").Raw(GuestMeJson());
                gb.Name("site").Raw(SiteJson());
                gb.Name("notifications").BeginArray().EndArray();
                gb.Name("threads").BeginArray().EndArray();
                SendOk(ctx, gb);
                return;
            }

            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Name("me").Raw(MeView(ctx.User, ctx.Session));
            b.Name("site").Raw(SiteJson());
            b.Name("notifications").BeginArray();
            List<Notification> notes = _store.NotificationsFor(ctx.User.Id, 0, 5);
            for (int i = 0; i < notes.Count; i++) b.Raw(NotificationView(notes[i], ctx.User));
            b.EndArray();
            b.Name("threads").BeginArray();
            List<ThreadInfo> threads = _store.ThreadsFor(ctx.User.Id);
            for (int i = 0; i < threads.Count && i < 5; i++) b.Raw(ThreadView(threads[i], ctx.User));
            b.EndArray();
            SendOk(ctx, b);
        }

        private void HandleLogout(ApiCtx ctx)
        {
            _sessions.Remove(ctx.Session.Id);
            ClearSessionCookie(ctx.Req, ctx.Resp);
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        // =========================================================== badges

        /// <summary>
        /// Grants every achievement the user has earned. Cheap counters, no side
        /// effects when nothing new is unlocked.
        /// </summary>
        private void GrantBadges(User u)
        {
            if (u == null || u.Deleted) return;
            List<string> added = Badges.Apply(_store, u);
            if (added.Count == 0) return;
            _store.MarkUserDirty(u);
            for (int i = 0; i < added.Count; i++)
            {
                _store.Notify(u.Id, u.Id, "badge", "unlocked the \"" + added[i] + "\" badge", "#/profile/" + u.Id);
                Log.Info("USER", "@" + u.Username + " unlocked badge " + added[i]);
            }
        }

        // =========================================================== mentions

        private void NotifyMentions(User author, string text, string link)
        {
            if (author == null || string.IsNullOrEmpty(text)) return;
            List<string> names = Util.Mentions(text);
            int sent = 0;
            for (int i = 0; i < names.Count && sent < 10; i++)
            {
                User target = _store.FindUser(names[i]);
                if (target == null || target.Deleted || target.Id == author.Id) continue;
                _store.Notify(target.Id, author.Id, "mention", "mentioned you", link);
                sent++;
            }
        }

        // ========================================================== settings

        private void HandleSettings(ApiCtx ctx)
        {
            if (IsMethod(ctx.Req, "GET"))
            {
                GrantBadges(ctx.User);
                JsonBuilder gb = new JsonBuilder(512);
                gb.BeginObject();
                gb.Name("user").Raw(UserView(ctx.User, ctx.User, true));
                gb.Name("site").Raw(SiteJson());
                SendOk(ctx, gb);
                return;
            }
            RequireMethod(ctx.Req.Method, "POST");

            if (ctx.Body.ContainsKey("theme"))
            {
                string theme = BodyStr(ctx, "theme", "").Trim().ToLowerInvariant();
                string[] allowed = _cfg.Themes();
                bool ok = false;
                for (int i = 0; i < allowed.Length; i++) if (allowed[i] == theme) ok = true;
                if (!ok) throw new ApiException(400, "bad-theme", "Unknown theme");
                ctx.User.Theme = theme;
            }
            if (ctx.Body.ContainsKey("skin"))
            {
                // a locked instance means only staff may restyle it: the setting
                // exists so a deployment can keep one consistent look
                if (_cfg.SkinLocked && !Perms.SeesAll(ctx.User))
                    throw new ApiException(403, "skin-locked", "The template is fixed by the administrator");
                string skin = BodyStr(ctx, "skin", "").Trim().ToLowerInvariant();
                if (skin != "" && Config.NormalizeSkin(skin) != skin && skin != "default")
                    throw new ApiException(400, "bad-skin", "Unknown template");
                // empty means "follow the site default", which is what a new account has
                ctx.User.Skin = skin.Length == 0 ? "" : Config.NormalizeSkin(skin);
            }
            if (ctx.Body.ContainsKey("effect"))
            {
                string fx = BodyStr(ctx, "effect", "").Trim().ToLowerInvariant();
                if (fx.Length > 24 || (fx.Length > 0 && !Config.IsSafeToken(fx)))
                    throw new ApiException(400, "bad-effect", "Unknown effect");
                ctx.User.Effect = fx;
            }
            if (ctx.Body.ContainsKey("font"))
            {
                string fnt = BodyStr(ctx, "font", "").Trim().ToLowerInvariant();
                if (fnt != "" && Config.NormalizeFont(fnt) != fnt)
                    throw new ApiException(400, "bad-font", "Unknown font set");
                ctx.User.Font = fnt;
            }
            if (ctx.Body.ContainsKey("pack"))
            {
                string pk = BodyStr(ctx, "pack", "").Trim().ToLowerInvariant();
                if (pk != "" && Config.NormalizePack(pk) != pk)
                    throw new ApiException(400, "bad-pack", "Unknown sound set");
                ctx.User.Pack = pk;
            }
            if (ctx.Body.ContainsKey("lang"))
            {
                string lang = BodyStr(ctx, "lang", "").Trim().ToLowerInvariant();
                if (lang != "ru" && lang != "en" && lang != "uk" && lang != "lt")
                    throw new ApiException(400, "bad-lang", "Unknown language");
                ctx.User.Lang = lang;
            }
            if (ctx.Body.ContainsKey("sound")) ctx.User.Sound = BodyBool(ctx, "sound", ctx.User.Sound);
            if (ctx.Body.ContainsKey("hideOnline")) ctx.User.HideOnline = BodyBool(ctx, "hideOnline", ctx.User.HideOnline);
            if (ctx.Body.ContainsKey("privacy"))
            {
                string p = BodyStr(ctx, "privacy", "").Trim().ToLowerInvariant();
                if (p != "public" && p != "friends" && p != "private")
                    throw new ApiException(400, "bad-privacy", "Unknown privacy level");
                ctx.User.Privacy = p;
            }
            if (ctx.Body.ContainsKey("privacyPrefs"))
            {
                // one flat string of scope=value pairs; unknown scopes are ignored
                Dictionary<string, object> prefs = Json.Get(ctx.Body, "privacyPrefs") as Dictionary<string, object>;
                if (prefs != null)
                {
                    Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (KeyValuePair<string, object> pair in prefs)
                    {
                        if (!Privacy.KnownScope(pair.Key)) continue;
                        map[pair.Key] = Privacy.Normalize(Convert.ToString(pair.Value));
                    }
                    ctx.User.PrivacyPrefs = Privacy.Serialize(map);
                }
                else
                {
                    // a raw string is accepted too, so the CLI can set it
                    ctx.User.PrivacyPrefs = Privacy.Serialize(Privacy.Parse(BodyStr(ctx, "privacyPrefs", "")));
                }
            }
            if (ctx.Body.ContainsKey("notifyMute"))
            {
                string[] allowed = new string[] { "like", "comment", "friend", "message", "wall", "group", "mention", "badge", "reaction", "repost" };
                List<string> mute = new List<string>();
                List<object> raw = Json.Get(ctx.Body, "notifyMute") as List<object>;
                if (raw != null)
                {
                    for (int i = 0; i < raw.Count; i++)
                    {
                        string type = (raw[i] as string ?? "").Trim().ToLowerInvariant();
                        if (type.Length == 0) continue;
                        bool known = false;
                        for (int k = 0; k < allowed.Length; k++) if (allowed[k] == type) known = true;
                        if (known && !mute.Contains(type)) mute.Add(type);
                    }
                }
                ctx.User.NotifyMute = Badges.Join(mute);
            }
            if (ctx.Body.ContainsKey("status"))
                ctx.User.Status = Util.SingleLine(BodyStr(ctx, "status", ""), _cfg.MaxStatusLength);
            _store.MarkUserDirty(ctx.User);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("user").Raw(UserView(ctx.User, ctx.User, true));
            SendOk(ctx, b);
        }

        private void HandlePassword(ApiCtx ctx)
        {
            string oldVerifier = BodyStr(ctx, "oldVerifier", "");
            string newVerifier = BodyStr(ctx, "newVerifier", "");
            if (!Crypto.IsHex(oldVerifier, 64, 64) || !Crypto.IsHex(newVerifier, 64, 64))
                throw new ApiException(400, "bad-verifier", "Bad verifier");
            if (!_store.CheckVerifier(ctx.User, oldVerifier))
                throw new ApiException(403, "bad-password", "Current password is wrong");

            string sessionSalt = Crypto.RandomHex(Crypto.SaltBytes);
            byte[] newKey = Crypto.DeriveKey(newVerifier, sessionSalt, _cfg.KdfIterations);
            _store.SetVerifier(ctx.User, newVerifier);
            _sessions.RemoveForUser(ctx.User.Id, ctx.Session.Id);

            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("sessionSalt", sessionSalt);
            b.Prop("ok", true);
            b.EndObject();
            // answer with the old key, then rotate the live session
            SendSealedKey(ctx.Req, ctx.Resp, ctx.Session.Key, 200, b.ToString());
            ctx.Session.Key = newKey;
            Log.Info("AUTH", "password changed for @" + ctx.User.Username);
        }

        /// <summary>
        /// Deletes the caller's own account. This is the real thing, not a soft
        /// delete: the posts, messages, comments and stickers go with it, and the
        /// media files those records owned are removed from disk. A "delete" that
        /// leaves everything readable under the old name is not what the person
        /// asked for.
        ///
        /// It needs the password (the same verifier the login uses), because an
        /// open session on a shared computer must not be enough to erase an account,
        /// and it refuses to remove the last administrator.
        /// </summary>
        private void HandleAccountDelete(ApiCtx ctx)
        {
            if (!_cfg.AllowAccountDelete)
                throw new ApiException(403, "delete-off", "Deleting your own account is disabled on this site");
            if (ctx.Session != null && ctx.Session.IsGuest)
                throw new ApiException(403, "guest", "A guest session has no account to delete");

            string verifier = BodyStr(ctx, "verifier", "");
            if (!Crypto.IsHex(verifier, 64, 64))
                throw new ApiException(400, "bad-verifier", "Bad verifier");
            if (!_store.CheckVerifier(ctx.User, verifier))
                throw new ApiException(403, "bad-password", "Current password is wrong");

            if (ctx.User.Role == "admin" && _cfg.ProtectLastAdmin && _store.CountAdmins() <= 1)
                throw new ApiException(400, "last-admin", "The last administrator cannot delete the account");

            string gone = "@" + ctx.User.Username;
            long id = ctx.User.Id;
            // the files the records own, collected before the records are gone
            List<string> files = _store.MediaFilesOf(id);
            int records = _store.HardDeleteUser(id);
            _sessions.RemoveForUser(id, null);
            for (int i = 0; i < files.Count; i++) _media.Delete(files[i]);
            Log.Warn("USER", gone + " deleted their own account (" + records + " records, " + files.Count + " files)");

            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("deleted", true);
            b.Prop("records", records);
            b.Prop("files", files.Count);
            SendOk(ctx, b);
        }

        // ============================================================== feed
        private void HandleFeed(ApiCtx ctx)
        {
            string tab = GetQuery(ctx.Query, "tab");
            if (tab == null) tab = "home";
            tab = tab.ToLowerInvariant();
            if (tab != "home" && tab != "global" && tab != "friends") tab = "home";
            // a guest has no friends, so "home" would always be empty
            if (ctx.Session != null && ctx.Session.IsGuest && tab == "home") tab = "global";
            int limit = LimitParam(ctx, 20, 50);
            long before = LongQuery(ctx, "before");
            long since = LongQuery(ctx, "since");

            // `since` is the "is anything new?" check: only posts newer than the id
            // the client already has, capped small because the pill only needs a
            // number and the newest handful.
            if (since > 0)
            {
                List<Post> fresh = _store.FeedSince(ctx.User.Id, tab, since, 20);
                JsonBuilder nb = new JsonBuilder(2048);
                nb.BeginObject();
                nb.Prop("tab", tab);
                AppendPosts(nb, "posts", fresh, ctx.User);
                nb.Prop("newCount", fresh.Count);
                nb.Prop("latest", fresh.Count == 0 ? since : fresh[0].Id);
                SendOk(ctx, nb);
                return;
            }

            List<Post> posts = _store.Feed(ctx.User.Id, tab, before, limit + 1);
            bool hasMore = posts.Count > limit;
            if (hasMore) posts.RemoveAt(posts.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Prop("tab", tab);
            AppendPosts(b, "posts", posts, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", posts.Count == 0 ? 0 : posts[posts.Count - 1].Id);
            SendOk(ctx, b);
        }

        private void HandleWall(ApiCtx ctx)
        {
            long userId = LongQuery(ctx, "user");
            User target = userId > 0 ? RequireUser(userId) : ctx.User;
            if (!CanViewProfile(ctx.User, target)) throw new ApiException(403, "private", "This profile is private");

            int limit = LimitParam(ctx, 20, 50);
            long before = LongQuery(ctx, "before");
            List<Post> posts = _store.Wall(target.Id, ctx.User.Id, before, limit + 1);
            bool hasMore = posts.Count > limit;
            if (hasMore) posts.RemoveAt(posts.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("user").Raw(UserView(target, ctx.User, true));
            AppendPosts(b, "posts", posts, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", posts.Count == 0 ? 0 : posts[posts.Count - 1].Id);
            b.Prop("canPost", CanPostOnWall(ctx.User, target));
            SendOk(ctx, b);
        }

        // ============================================================= posts

        private void HandlePost(ApiCtx ctx)
        {
            if (IsMethod(ctx.Req, "GET"))
            {
                long id = LongQuery(ctx, "id");
                Post p = RequirePost(id);
                if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
                int limit = LimitParam(ctx, 30, 100);
                List<Comment> comments = _store.CommentsFor(p.Id, 0, limit);
                JsonBuilder gb = new JsonBuilder(4096);
                gb.BeginObject();
                gb.Name("post").Raw(PostView(p, ctx.User));
                gb.Name("comments").BeginArray();
                for (int i = comments.Count - 1; i >= 0; i--) gb.Raw(CommentView(comments[i], ctx.User));
                gb.EndArray();
                SendOk(ctx, gb);
                return;
            }

            RequireMethod(ctx.Req.Method, "POST");
            if (!Allow(ctx.User.Id, "post", _cfg.PostsPer10Min, 600))
                throw new ApiException(429, "slow-down", "You are posting too fast");

            string text = Util.CleanText(BodyStr(ctx, "body", ""), _cfg.MaxPostLength);
            string imageData = BodyStr(ctx, "image", "");
            string video = BodyStr(ctx, "video", "").Trim();
            if (video.Length > 0 && !Util.IsHttpUrl(video))
                throw new ApiException(400, "bad-video", "Video link must start with http:// or https://");
            long wallId = BodyLong(ctx, "wall", 0);
            long groupId = BodyLong(ctx, "group", 0);
            string visibility = BodyStr(ctx, "visibility", "public").Trim().ToLowerInvariant();
            if (visibility != "public" && visibility != "friends" && visibility != "private") visibility = "public";
            if (text.Length == 0 && string.IsNullOrEmpty(imageData) && video.Length == 0 &&
                Json.Get(ctx.Body, "poll") == null)
                throw new ApiException(400, "empty", "Write something first");

            Group postGroup = null;
            if (groupId > 0)
            {
                Group g = _store.FindGroup(groupId);
                if (g == null) throw new ApiException(404, "no-group", "Group not found");
                if (!g.Members.Contains(ctx.User.Id) && g.Owner != ctx.User.Id)
                    throw new ApiException(403, "not-member", "Join the community first");
                if (g.PostPolicy == "editors" && !SocialStore.CanModerate(g, ctx.User))
                    throw new ApiException(403, "editors-only", "Only the community editors post here");
                wallId = 0;
                // The community gate decides who may read the wall (see VisibleTo),
                // so the post itself is stored as public; otherwise a member's post
                // in a closed community would look "private" to everybody.
                visibility = "public";
                postGroup = g;
            }
            else if (wallId > 0)
            {
                User wall = RequireUser(wallId);
                if (wall.Id != ctx.User.Id)
                {
                    if (!CanViewProfile(ctx.User, wall)) throw new ApiException(403, "private", "This profile is private");
                    if (!_store.AreFriends(ctx.User.Id, wall.Id))
                        throw new ApiException(403, "not-friend", "You can only post on friends' walls");
                }
            }

            // Validate the schedule and the poll BEFORE anything is written. They used
            // to be checked after CreatePost, so a bad schedule answered 400 while a
            // live, unscheduled post sat in the feed and nothing rolled it back.
            DateTime scheduledFor = DateTime.MinValue;
            string scheduledRaw = BodyStr(ctx, "scheduledFor", "").Trim();
            if (scheduledRaw.Length > 0)
            {
                DateTime when;
                if (!DateTime.TryParse(scheduledRaw, CultureInfo.InvariantCulture,
                                       DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out when))
                    throw new ApiException(400, "bad-schedule", "Bad publication time");
                if (when <= DateTime.UtcNow.AddMinutes(-1))
                    throw new ApiException(400, "bad-schedule", "Pick a time in the future");
                if (when > DateTime.UtcNow.AddDays(365))
                    throw new ApiException(400, "bad-schedule", "That is too far in the future");
                scheduledFor = when;
            }

            string pollQuestion = "";
            List<string> pollOptions = null;
            Dictionary<string, object> poll = Json.Get(ctx.Body, "poll") as Dictionary<string, object>;
            if (poll != null)
            {
                pollQuestion = Util.SingleLine(Json.GetString(poll, "question", ""), Polls.MaxQuestionLength);
                List<object> rawOptions = Json.Get(poll, "options") as List<object>;
                pollOptions = new List<string>();
                if (rawOptions != null)
                {
                    for (int i = 0; i < rawOptions.Count && pollOptions.Count < Polls.MaxOptions; i++)
                    {
                        string o = Util.SingleLine(rawOptions[i] as string ?? "", Polls.MaxOptionLength);
                        if (o.Length > 0) pollOptions.Add(o);
                    }
                }
                if (pollQuestion.Length == 0) throw new ApiException(400, "bad-poll", "A poll needs a question");
                if (pollOptions.Count < 2) throw new ApiException(400, "bad-poll", "A poll needs at least two options");
            }

            string image = "";
            if (!string.IsNullOrEmpty(imageData))
            {
                string err;
                image = _media.SaveDataUrl(imageData, "post", _cfg.MaxPostImageKB, out err);
                if (image == null) throw new ApiException(400, err, "Image could not be saved");
            }

            Post post = _store.CreatePost(ctx.User.Id, wallId, groupId, text, image, visibility);
            post.Video = Util.SingleLine(video, 500);
            // direct writes on the row need the dirty flag: the supervisor may flush
            // between CreatePost and here, and then the video link would be lost
            if (post.Video.Length > 0) _store.MarkPostDirty(post);
            if (scheduledFor != DateTime.MinValue)
            {
                post.ScheduledFor = scheduledFor;
                _store.MarkPostDirty(post);
            }
            if (pollOptions != null) _store.SetPoll(post.Id, pollQuestion, pollOptions);

            ctx.User.LastPostAt = DateTime.UtcNow;
            _store.MarkUserDirty(ctx.User);
            _stats.OnPost();

            if (wallId > 0 && wallId != ctx.User.Id)
                _store.Notify(wallId, ctx.User.Id, "wall", "posted on your wall", "#/post/" + post.Id);
            if (postGroup != null)
            {
                if (postGroup.PostPolicy == "review" && !SocialStore.CanModerate(postGroup, ctx.User))
                {
                    // the post waits for an editor; nobody sees it yet
                    post.Pending = true;
                    _store.MarkPostDirty(post);
                    NotifyGroupModerators(postGroup, ctx.User, "sent a post for review", "#/group/" + postGroup.Id);
                    Log.Info("GROUP", "post #" + post.Id + " queued in " + postGroup.Name);
                }
                else if (postGroup.Owner != ctx.User.Id)
                {
                    _store.Notify(postGroup.Owner, ctx.User.Id, "group", "posted in " + postGroup.Name,
                                  "#/group/" + postGroup.Id);
                }
            }
            GrantBadges(ctx.User);
            NotifyMentions(ctx.User, text, "#/post/" + post.Id);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("post").Raw(PostView(post, ctx.User));
            SendOk(ctx, b);
        }

        private void HandlePostDelete(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Post p = RequirePost(id);
            if (!CanDeletePost(ctx.User, p)) throw new ApiException(403, "forbidden", "You cannot delete this post");
            if (!string.IsNullOrEmpty(p.Image)) _media.Delete(p.Image);
            // a repost also takes one off the original's counter
            _store.DetachRepost(id);
            _store.DeletePost(id, false);
            Log.Info("DATA", "post #" + id + " deleted by @" + ctx.User.Username);
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        private void HandlePostEdit(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Post p = RequirePost(id);
            if (!CanEditPost(ctx.User, p)) throw new ApiException(403, "forbidden", "You cannot edit this post");
            if (!Perms.Has(ctx.User, Perms.Posts) && _cfg.EditWindowMin > 0 &&
                (DateTime.UtcNow - p.Created).TotalMinutes > _cfg.EditWindowMin)
                throw new ApiException(403, "edit-window", "The edit window has expired");

            string text = Util.CleanText(BodyStr(ctx, "body", p.Body), _cfg.MaxPostLength);
            string video = BodyStr(ctx, "video", p.Video).Trim();
            if (video.Length > 0 && !Util.IsHttpUrl(video))
                throw new ApiException(400, "bad-video", "Video link must start with http:// or https://");

            string visibility = BodyStr(ctx, "visibility", p.Visibility).Trim().ToLowerInvariant();
            if (visibility != "public" && visibility != "friends" && visibility != "private")
                visibility = p.Visibility;

            // The picture is decided first but *not* deleted yet: the revision saved
            // below may still point at the old file, and a history entry showing a
            // broken image is worse than no history at all.
            string image = p.Image;
            string oldImage = "";
            string imageAction = BodyStr(ctx, "imageAction", "keep").Trim().ToLowerInvariant();
            if (imageAction == "remove")
            {
                oldImage = p.Image;
                image = "";
            }
            else if (imageAction == "replace")
            {
                string imageData = BodyStr(ctx, "image", "");
                string err;
                string url = _media.SaveDataUrl(imageData, "post", _cfg.MaxPostImageKB, out err);
                if (url == null) throw new ApiException(400, err, "Image could not be saved");
                oldImage = p.Image;
                image = url;
            }

            if (text.Length == 0 && string.IsNullOrEmpty(image) && video.Length == 0)
                throw new ApiException(400, "empty", "Write something first");

            // Save the version being replaced, but only when something actually
            // changed: opening the editor and pressing save must not add a revision,
            // must not bump the counter and must not say "edited" on a post nobody
            // touched. A no-op edit is a no-op all the way through.
            bool changed = text != p.Body || video != p.Video || visibility != p.Visibility ||
                           image != p.Image;
            if (!changed)
            {
                JsonBuilder same = new JsonBuilder(1024);
                same.BeginObject();
                same.Name("post").Raw(PostView(p, ctx.User));
                same.Prop("unchanged", true);
                SendOk(ctx, same);
                return;
            }

            bool kept = false;
            if (_cfg.PostEditHistory)
            {
                _store.RecordPostEdit(p, ctx.User.Id, _cfg.PostEditsKeep);
                kept = true;
            }

            // The old file is only removed when nothing points at it any more. With
            // history on, the revision just saved is a reference, so the picture
            // stays on disk and the storage audit knows it is not an orphan.
            if (oldImage.Length > 0 && oldImage != image && !kept) _media.Delete(oldImage);

            _store.UpdatePost(p.Id, text, image, video, visibility);
            Log.Info("DATA", "post #" + p.Id + " edited by @" + ctx.User.Username);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("post").Raw(PostView(p, ctx.User));
            SendOk(ctx, b);
        }

        /// <summary>
        /// The revision history of one post. Only the author and the staff may read
        /// it: "edited 3 times" is public (it is on the post), but the *old text* is
        /// not, or editing a typo would leave your first draft readable forever.
        /// </summary>
        private void HandlePostEdits(ApiCtx ctx)
        {
            long id = LongQuery(ctx, "id");
            Post p = RequirePost(id);
            bool mine = p.Author == ctx.User.Id;
            if (!mine && !Perms.SeesAll(ctx.User))
                throw new ApiException(403, "forbidden", "Only the author can see the edit history");

            List<PostEdit> edits = _store.PostEdits(p.Id);
            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Prop("post", p.Id);
            // the current version comes first, so the list reads newest to oldest
            b.Prop("count", p.EditCount > 0 ? p.EditCount
                : (p.Edited == DateTime.MinValue ? 0 : 1));
            b.Name("revisions").BeginArray();
            b.BeginObject();
            b.Prop("current", true);
            b.Prop("body", p.Body);
            b.Prop("image", p.Image);
            b.Prop("video", p.Video);
            b.Prop("visibility", p.Visibility);
            b.Prop("created", p.Edited == DateTime.MinValue ? Util.Iso(p.Created) : Util.Iso(p.Edited));
            b.Name("editor").Raw(UserSummary(_store.FindUser(p.Author)));
            b.EndObject();
            for (int i = 0; i < edits.Count; i++)
            {
                PostEdit e = edits[i];
                b.BeginObject();
                b.Prop("id", e.Id);
                b.Prop("body", e.Body);
                b.Prop("image", e.Image);
                b.Prop("video", e.Video);
                b.Prop("visibility", e.Visibility);
                b.Prop("created", Util.Iso(e.Created));
                b.Name("editor").Raw(UserSummary(_store.FindUser(e.Editor)));
                b.EndObject();
            }
            b.EndArray();
            b.Prop("kept", _cfg.PostEditHistory);
            SendOk(ctx, b);
        }

        private void HandlePostPin(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Post p = RequirePost(id);
            if (!CanPinPost(ctx.User, p)) throw new ApiException(403, "forbidden", "You cannot pin this post");
            bool on = BodyBool(ctx, "on", true);
            _store.PinPost(p.Id, on);
            Log.Info("DATA", "post #" + p.Id + (on ? " pinned" : " unpinned") + " by @" + ctx.User.Username);

            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("pinned", p.Pinned);
            SendOk(ctx, b);
        }

        private void HandlePostRepost(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Post origin = RequirePost(id);
            if (!CanViewPost(ctx.User, origin))
                throw new ApiException(403, "private", "This post is not available");
            if (!Allow(ctx.User.Id, "post", _cfg.PostsPer10Min, 600))
                throw new ApiException(429, "slow-down", "You are posting too fast");

            // reposting a repost points at the first original, like VK does
            long target = origin.RepostOf > 0 ? origin.RepostOf : origin.Id;
            string comment = Util.CleanText(BodyStr(ctx, "body", ""), _cfg.MaxPostLength);
            string visibility = BodyStr(ctx, "visibility", "public").Trim().ToLowerInvariant();
            if (visibility != "public" && visibility != "friends" && visibility != "private")
                visibility = "public";

            Post post = _store.CreatePost(ctx.User.Id, 0, 0, comment, "", visibility, target);
            ctx.User.LastPostAt = DateTime.UtcNow;
            _store.MarkUserDirty(ctx.User);
            _stats.OnPost();
            GrantBadges(ctx.User);

            Post first = _store.FindPost(target);
            if (first != null && first.Author != ctx.User.Id)
                _store.Notify(first.Author, ctx.User.Id, "repost", "shared your post", "#/post/" + post.Id);

            Log.Debug("DATA", "post #" + target + " reposted as #" + post.Id + " by @" + ctx.User.Username);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("post").Raw(PostView(post, ctx.User));
            SendOk(ctx, b);
        }

        private void HandlePostReact(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string emoji = BodyStr(ctx, "emoji", "").Trim();
            if (!Reactions.IsPostAllowed(emoji))
                throw new ApiException(400, "bad-emoji", "That reaction is not supported");
            Post p = RequirePost(id);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            Post updated = _store.ReactPost(p.Id, ctx.User.Id, emoji);
            if (updated == null) throw new ApiException(404, "no-post", "Post not found");

            // tell the author, but only when the reaction actually stuck
            if (p.Author != ctx.User.Id && Reactions.Mine(updated.Reactions, ctx.User.Id) == emoji)
                _store.Notify(p.Author, ctx.User.Id, "reaction", "reacted " + emoji + " to your post", "#/post/" + p.Id);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("post").Raw(PostView(updated, ctx.User));
            SendOk(ctx, b);
        }

        private void HandlePollVote(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "post", 0);
            int option = (int)BodyLong(ctx, "option", -1);
            Post p = RequirePost(id);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            if (!Polls.Has(p)) throw new ApiException(400, "no-poll", "This post has no poll");
            if (option < 0 || option >= Polls.Options(p).Count)
                throw new ApiException(400, "bad-option", "Unknown poll option");
            int mine = _store.VotePoll(p.Id, ctx.User.Id, option);
            Log.Debug("DATA", "poll vote on #" + p.Id + " by @" + ctx.User.Username + " -> " + mine);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("post").Raw(PostView(p, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleLikes(ApiCtx ctx)
        {
            long id = LongQuery(ctx, "post");
            Post p = RequirePost(id);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            int limit = LimitParam(ctx, 50, 200);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("users").BeginArray();
            int shown = 0;
            for (int i = p.Likes.Count - 1; i >= 0 && shown < limit; i--)
            {
                User u = _store.FindUser(p.Likes[i]);
                if (u == null || u.Deleted) continue;
                b.Raw(UserView(u, ctx.User, false));
                shown++;
            }
            b.EndArray();
            b.Prop("total", p.Likes.Count);
            SendOk(ctx, b);
        }

        private void HandlePhotos(ApiCtx ctx)
        {
            long userId = LongQuery(ctx, "user");
            User target = userId > 0 ? RequireUser(userId) : ctx.User;
            if (target == null || target.Deleted) throw new ApiException(404, "no-user", "User not found");
            if (!CanViewProfile(ctx.User, target)) throw new ApiException(403, "private", "This profile is private");

            int limit = LimitParam(ctx, 24, 60);
            long before = LongQuery(ctx, "before");
            List<Post> raw = _store.PhotoPosts(target.Id, before, limit + 12);
            List<Post> photos = new List<Post>();
            for (int i = 0; i < raw.Count; i++)
            {
                if (!CanViewPost(ctx.User, raw[i])) continue;
                photos.Add(raw[i]);
                if (photos.Count > limit) break;
            }
            bool hasMore = photos.Count > limit;
            if (hasMore) photos.RemoveAt(photos.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("user").Raw(UserSummary(target));
            AppendPhotos(b, "photos", photos);
            b.Prop("hasMore", hasMore);
            b.Prop("next", photos.Count == 0 ? 0 : photos[photos.Count - 1].Id);
            SendOk(ctx, b);
        }

        private void AppendPhotos(JsonBuilder b, string name, List<Post> posts)
        {
            b.Name(name).BeginArray();
            for (int i = 0; i < posts.Count; i++)
            {
                Post p = posts[i];
                b.BeginObject();
                b.Prop("id", p.Id);
                b.Prop("image", p.Image);
                b.Prop("created", Util.Iso(p.Created));
                b.Prop("likes", p.Likes.Count);
                b.Prop("comments", p.Comments);
                b.Prop("album", p.Album);
                b.EndObject();
            }
            b.EndArray();
        }

        private void HandleBookmark(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Post p = RequirePost(id);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            bool on = _store.ToggleBookmark(ctx.User.Id, id);
            if (on) GrantBadges(ctx.User);
            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("bookmarked", on);
            b.Prop("total", _store.CountBookmarks(ctx.User.Id));
            SendOk(ctx, b);
        }

        private void HandleBookmarks(ApiCtx ctx)
        {
            int limit = LimitParam(ctx, 20, 50);
            long before = LongQuery(ctx, "before");
            List<Post> posts = _store.BookmarksFor(ctx.User.Id, before, limit + 1);
            bool hasMore = posts.Count > limit;
            if (hasMore) posts.RemoveAt(posts.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            AppendPosts(b, "posts", posts, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", posts.Count == 0 ? 0 : posts[posts.Count - 1].Id);
            b.Prop("total", _store.CountBookmarks(ctx.User.Id));
            SendOk(ctx, b);
        }

        private void HandleLike(ApiCtx ctx)        {
            long id = BodyLong(ctx, "id", 0);
            Post p = RequirePost(id);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            if (!Allow(ctx.User.Id, "like", _cfg.LikesPerMin, 60))
                throw new ApiException(429, "slow-down", "Too many likes");

            bool liked = _store.ToggleLike(id, ctx.User.Id);
            if (liked)
            {
                _stats.OnLike();
                if (p.Author != ctx.User.Id)
                    _store.Notify(p.Author, ctx.User.Id, "like", "liked your post", "#/post/" + p.Id);
                GrantBadges(ctx.User);
                GrantBadges(_store.FindUser(p.Author));
            }

            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("liked", liked);
            b.Prop("likes", p.Likes.Count);
            SendOk(ctx, b);
        }

        private void HandleComments(ApiCtx ctx)
        {
            long postId = LongQuery(ctx, "post");
            Post p = RequirePost(postId);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            int limit = LimitParam(ctx, 30, 100);
            long before = LongQuery(ctx, "before");
            List<Comment> comments = _store.CommentsFor(postId, before, limit + 1);
            bool hasMore = comments.Count > limit;
            if (hasMore) comments.RemoveAt(comments.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("comments").BeginArray();
            for (int i = comments.Count - 1; i >= 0; i--) b.Raw(CommentView(comments[i], ctx.User));
            b.EndArray();
            b.Prop("hasMore", hasMore);
            b.Prop("next", comments.Count == 0 ? 0 : comments[comments.Count - 1].Id);
            SendOk(ctx, b);
        }

        private void HandleComment(ApiCtx ctx)
        {
            long postId = BodyLong(ctx, "post", 0);
            Post p = RequirePost(postId);
            if (!CanViewPost(ctx.User, p)) throw new ApiException(403, "private", "This post is not available");
            if (!Allow(ctx.User.Id, "comment", _cfg.CommentsPer10Min, 600))
                throw new ApiException(429, "slow-down", "You are commenting too fast");
            string text = Util.CleanText(BodyStr(ctx, "body", ""), _cfg.MaxCommentLength);
            if (text.Length == 0) throw new ApiException(400, "empty", "Write something first");

            Comment c = _store.AddComment(postId, ctx.User.Id, text);
            if (c == null) throw new ApiException(404, "no-post", "Post not found");
            ctx.User.LastCommentAt = DateTime.UtcNow;
            _store.MarkUserDirty(ctx.User);
            _stats.OnComment();

            if (p.Author != ctx.User.Id)
                _store.Notify(p.Author, ctx.User.Id, "comment", "commented on your post", "#/post/" + p.Id);
            if (p.Wall > 0 && p.Wall != ctx.User.Id && p.Wall != p.Author)
                _store.Notify(p.Wall, ctx.User.Id, "comment", "commented on a post on your wall", "#/post/" + p.Id);
            GrantBadges(ctx.User);
            GrantBadges(_store.FindUser(p.Author));
            NotifyMentions(ctx.User, text, "#/post/" + p.Id);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("comment").Raw(CommentView(c, ctx.User));
            b.Prop("comments", p.Comments);
            SendOk(ctx, b);
        }

        private void HandleCommentDelete(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Comment c = _store.FindComment(id);
            if (c == null || c.Deleted) throw new ApiException(404, "no-comment", "Comment not found");
            if (!CanDeleteComment(ctx.User, c)) throw new ApiException(403, "forbidden", "You cannot delete this comment");
            _store.DeleteComment(id);
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        // =========================================================== profile

        private void HandleProfile(ApiCtx ctx)
        {
            if (IsMethod(ctx.Req, "GET"))
            {
                long id = LongQuery(ctx, "user");
                string username = GetQuery(ctx.Query, "username");
                User target;
                if (!string.IsNullOrEmpty(username)) target = _store.FindUser(username);
                else target = id > 0 ? RequireUser(id) : ctx.User;
                if (target == null || target.Deleted) throw new ApiException(404, "no-user", "User not found");
                if (!CanViewProfile(ctx.User, target)) throw new ApiException(403, "private", "This profile is private");

                List<Post> posts = _store.Wall(target.Id, ctx.User.Id, 0, 10);
                List<User> friends = _store.FriendsOf(target.Id);
                if (friends.Count > 12) friends.RemoveRange(12, friends.Count - 12);
                List<Group> groups = _store.GroupsFor(target.Id);
                if (groups.Count > 10) groups.RemoveRange(10, groups.Count - 10);

                JsonBuilder gb = new JsonBuilder(8192);
                gb.BeginObject();
                gb.Name("user").Raw(UserView(target, ctx.User, true));
                AppendPosts(gb, "posts", posts, ctx.User);
                gb.Name("friends").BeginArray();
                for (int i = 0; i < friends.Count; i++) gb.Raw(UserView(friends[i], ctx.User, false));
                gb.EndArray();
                gb.Name("groups").BeginArray();
                for (int i = 0; i < groups.Count; i++) gb.Raw(GroupView(groups[i], ctx.User));
                gb.EndArray();

                List<Post> photoPosts = _store.PhotoPosts(target.Id, 0, 24);
                List<Post> visiblePhotos = new List<Post>();
                for (int i = 0; i < photoPosts.Count && visiblePhotos.Count < 9; i++)
                    if (CanViewPost(ctx.User, photoPosts[i])) visiblePhotos.Add(photoPosts[i]);
                AppendPhotos(gb, "photos", visiblePhotos);

                gb.Prop("canPost", CanPostOnWall(ctx.User, target));
                bool moreGifts;
                List<Gift> gifts = _store.GiftsTo(target.Id, 0, 6, out moreGifts);
                gb.Name("gifts").BeginArray();
                for (int i = 0; i < gifts.Count; i++) gb.Raw(GiftJson(gifts[i], ctx.User));
                gb.EndArray();
                gb.Prop("giftCount", _store.CountGifts(target.Id));
                gb.Prop("canGift", _cfg.GiftsEnabled && target.Id != ctx.User.Id &&
                                   !_store.IsBlocked(target.Id, ctx.User.Id));
                SendOk(ctx, gb);
                return;
            }

            RequireMethod(ctx.Req.Method, "POST");
            if (ctx.Body.ContainsKey("displayName"))
                ctx.User.DisplayName = Util.DisplayName(BodyStr(ctx, "displayName", ""), ctx.User.Username, _cfg.MaxNameLength);
            if (ctx.Body.ContainsKey("bio"))
                ctx.User.Bio = Util.CleanText(BodyStr(ctx, "bio", ""), _cfg.MaxBioLength);
            if (ctx.Body.ContainsKey("city"))
                ctx.User.City = Util.SingleLine(BodyStr(ctx, "city", ""), 80);
            if (ctx.Body.ContainsKey("country"))
                ctx.User.Country = Util.SingleLine(BodyStr(ctx, "country", ""), 80);
            if (ctx.Body.ContainsKey("birthday"))
            {
                string bd = BodyStr(ctx, "birthday", "").Trim();
                if (bd.Length > 0)
                {
                    DateTime parsed;
                    if (!DateTime.TryParseExact(bd, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                                DateTimeStyles.None, out parsed) || parsed.Year < 1900)
                        throw new ApiException(400, "bad-birthday", "Birthday must be YYYY-MM-DD");
                }
                ctx.User.Birthday = bd;
            }
            if (ctx.Body.ContainsKey("gender"))
            {
                string g = BodyStr(ctx, "gender", "").Trim().ToLowerInvariant();
                if (g != "" && g != "m" && g != "f" && g != "other")
                    throw new ApiException(400, "bad-gender", "Unknown gender");
                ctx.User.Gender = g;
            }
            if (ctx.Body.ContainsKey("website"))
            {
                string site = BodyStr(ctx, "website", "").Trim();
                if (site.Length > 0 && !site.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !site.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    throw new ApiException(400, "bad-website", "Website must start with http:// or https://");
                ctx.User.Website = Util.SingleLine(site, 200);
            }
            if (ctx.Body.ContainsKey("email"))
            {
                string email = BodyStr(ctx, "email", "").Trim();
                if (email.Length > 0 && !Util.IsValidEmail(email))
                    throw new ApiException(400, "bad-email", "Bad email address");
                ctx.User.Email = Util.SingleLine(email, 160);
            }
            if (ctx.Body.ContainsKey("status"))
                ctx.User.Status = Util.SingleLine(BodyStr(ctx, "status", ""), _cfg.MaxStatusLength);
            if (ctx.Body.ContainsKey("favGames"))
                ctx.User.FavGames = Util.SingleLine(BodyStr(ctx, "favGames", ""), 200);
            if (ctx.Body.ContainsKey("favMovies"))
                ctx.User.FavMovies = Util.SingleLine(BodyStr(ctx, "favMovies", ""), 200);
            if (ctx.Body.ContainsKey("favMusic"))
                ctx.User.FavMusic = Util.SingleLine(BodyStr(ctx, "favMusic", ""), 200);
            if (ctx.Body.ContainsKey("favBooks"))
                ctx.User.FavBooks = Util.SingleLine(BodyStr(ctx, "favBooks", ""), 200);
            if (ctx.Body.ContainsKey("mood"))
            {
                string mood = BodyStr(ctx, "mood", "").Trim().ToLowerInvariant();
                if (mood != "" && mood != "happy" && mood != "sad" && mood != "neutral")
                    throw new ApiException(400, "bad-mood", "Unknown mood");
                ctx.User.Mood = mood;
            }
            _store.MarkUserDirty(ctx.User);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("user").Raw(UserView(ctx.User, ctx.User, true));
            SendOk(ctx, b);
        }

        private void HandleAvatar(ApiCtx ctx)
        {
            string data = BodyStr(ctx, "data", "");
            string err;
            string url = _media.SaveDataUrl(data, "avatar", _cfg.MaxAvatarKB, out err);
            if (url == null) throw new ApiException(400, err, "Avatar could not be saved");
            string old = ctx.User.Avatar;
            ctx.User.Avatar = url;
            _store.MarkUserDirty(ctx.User);
            if (!string.IsNullOrEmpty(old)) _media.Delete(old);

            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("avatar", url);
            SendOk(ctx, b);
        }

        private void HandleCover(ApiCtx ctx)
        {
            // the strip above the avatar; a wide picture, so a slightly bigger cap
            // than an avatar but still small
            string data = BodyStr(ctx, "data", "");
            if (data.Length == 0)
            {
                // clearing the cover falls back to the gradient
                string previous = ctx.User.Cover;
                ctx.User.Cover = "";
                _store.MarkUserDirty(ctx.User);
                if (!string.IsNullOrEmpty(previous)) _media.Delete(previous);
                JsonBuilder cleared = new JsonBuilder(64);
                cleared.BeginObject().Prop("cover", "");
                SendOk(ctx, cleared);
                return;
            }

            string err;
            string url = _media.SaveDataUrl(data, "avatar", _cfg.MaxAvatarKB * 2, out err);
            if (url == null) throw new ApiException(400, err, "Cover could not be saved");
            string old = ctx.User.Cover;
            ctx.User.Cover = url;
            _store.MarkUserDirty(ctx.User);
            if (!string.IsNullOrEmpty(old)) _media.Delete(old);

            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("cover", url);
            SendOk(ctx, b);
        }

        // ============================================================= people

        private void HandlePeople(ApiCtx ctx)
        {
            string q = GetQuery(ctx.Query, "q");
            int limit = LimitParam(ctx, 24, 60);
            int offset = 0;
            string off = GetQuery(ctx.Query, "offset");
            if (!string.IsNullOrEmpty(off)) int.TryParse(off, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset);

            List<User> users;
            if (!string.IsNullOrEmpty(q)) users = _store.SearchUsers(q, 200);
            else
            {
                users = _store.AllUsers();
                users.Sort(delegate(User x, User y) { return y.LastSeen.CompareTo(x.LastSeen); });
            }
            int total = users.Count;
            if (offset > 0 && offset < users.Count) users.RemoveRange(0, offset);
            else if (offset >= users.Count) users.Clear();
            if (users.Count > limit) users.RemoveRange(limit, users.Count - limit);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("users").BeginArray();
            for (int i = 0; i < users.Count; i++) b.Raw(UserView(users[i], ctx.User, false));
            b.EndArray();
            b.Prop("total", total);
            b.Prop("offset", offset);
            b.Prop("hasMore", offset + users.Count < total);
            SendOk(ctx, b);
        }

        private void HandleSearch(ApiCtx ctx)
        {
            string q = GetQuery(ctx.Query, "q");
            if (string.IsNullOrEmpty(q) || q.Trim().Length < 2)
            {
                JsonBuilder empty = new JsonBuilder(64);
                empty.BeginObject();
                empty.Name("users").BeginArray().EndArray();
                empty.Name("posts").BeginArray().EndArray();
                SendOk(ctx, empty);
                return;
            }
            if (!Allow(ctx.User.Id, "search", _cfg.SearchPerMin, 60))
                throw new ApiException(429, "slow-down", "Too many searches");

            List<User> users = _store.SearchUsers(q, 12);
            List<Post> posts = _store.SearchPosts(q, 20);
            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("users").BeginArray();
            for (int i = 0; i < users.Count; i++) b.Raw(UserView(users[i], ctx.User, false));
            b.EndArray();
            AppendPosts(b, "posts", posts, ctx.User);
            SendOk(ctx, b);
        }

        private void HandleSearchPosts(ApiCtx ctx)
        {
            if (!Allow(ctx.User.Id, "search", _cfg.SearchPerMin, 60))
                throw new ApiException(429, "slow-down", "Too many searches");

            string authorRaw = GetQuery(ctx.Query, "author");
            long authorId;
            if (!string.IsNullOrEmpty(authorRaw) && long.TryParse(authorRaw, out authorId) && authorId > 0)
            {
                // allow ?author=username too
                if (_store.FindUser(authorId) == null)
                {
                    User byName = _store.FindUser(authorRaw);
                    if (byName != null) authorRaw = byName.Id.ToString(CultureInfo.InvariantCulture);
                }
            }

            PostFilter filter = PostFilter.Parse(GetQuery(ctx.Query, "q"), authorRaw,
                GetQuery(ctx.Query, "tag"), GetQuery(ctx.Query, "media"),
                GetQuery(ctx.Query, "since"), GetQuery(ctx.Query, "until"),
                GetQuery(ctx.Query, "sort"));

            if (filter.IsEmpty)
                throw new ApiException(400, "empty-search", "Pick a query or a filter first");

            int limit = LimitParam(ctx, 20, 50);
            bool hasMore;
            List<Post> posts = _store.SearchPosts(filter, ctx.User.Id, limit + 1, out hasMore);
            if (posts.Count > limit) posts.RemoveAt(posts.Count - 1);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            AppendPosts(b, "posts", posts, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", posts.Count == 0 ? 0 : posts[posts.Count - 1].Id);
            b.Prop("total", posts.Count);
            b.Prop("sort", filter.Sort);
            SendOk(ctx, b);
        }

        // ============================================================ drafts

        private void HandleDrafts(ApiCtx ctx)
        {
            List<Draft> drafts = _store.DraftsFor(ctx.User.Id);
            List<Post> scheduled = _store.ScheduledFor(ctx.User.Id);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("drafts").BeginArray();
            for (int i = 0; i < drafts.Count; i++)
            {
                Draft d = drafts[i];
                b.BeginObject()
                    .Prop("id", d.Id)
                    .Prop("body", d.Body)
                    .Prop("video", d.Video)
                    .Prop("visibility", d.Visibility)
                    .Prop("wall", d.Wall)
                    .Prop("group", d.Group)
                    .Prop("pollQuestion", d.PollQuestion)
                    .Prop("pollOptions", d.PollOptions)
                    .Prop("created", Util.Iso(d.Created))
                    .Prop("updated", Util.Iso(d.Updated))
                    .EndObject();
            }
            b.EndArray();
            AppendPosts(b, "scheduled", scheduled, ctx.User);
            SendOk(ctx, b);
        }

        private void HandleDraftSave(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string body = Util.CleanText(BodyStr(ctx, "body", ""), _cfg.MaxPostLength);
            string video = BodyStr(ctx, "video", "").Trim();
            if (video.Length > 0 && !Util.IsHttpUrl(video))
                throw new ApiException(400, "bad-video", "Video link must start with http:// or https://");

            string visibility = BodyStr(ctx, "visibility", "public").Trim().ToLowerInvariant();
            if (visibility != "public" && visibility != "friends" && visibility != "private") visibility = "public";

            string question = "";
            string options = "";
            Dictionary<string, object> poll = Json.Get(ctx.Body, "poll") as Dictionary<string, object>;
            if (poll != null)
            {
                question = Util.SingleLine(Json.GetString(poll, "question", ""), Polls.MaxQuestionLength);
                List<object> rawOptions = Json.Get(poll, "options") as List<object>;
                List<string> clean = new List<string>();
                if (rawOptions != null)
                {
                    for (int i = 0; i < rawOptions.Count && clean.Count < Polls.MaxOptions; i++)
                    {
                        string o = Util.SingleLine(rawOptions[i] as string ?? "", Polls.MaxOptionLength);
                        if (o.Length > 0) clean.Add(o);
                    }
                }
                options = string.Join("\n", clean.ToArray());
            }

            if (body.Length == 0 && video.Length == 0 && question.Length == 0)
                throw new ApiException(400, "empty", "Nothing to save yet");

            if (_store.CountDrafts(ctx.User.Id) >= 50 && id <= 0)
                throw new ApiException(400, "too-many-drafts", "Delete an old draft first");

            Draft d = _store.SaveDraft(id, ctx.User.Id, body, video, visibility,
                BodyLong(ctx, "wall", 0), BodyLong(ctx, "group", 0), question, options);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Prop("id", d.Id);
            b.Prop("updated", Util.Iso(d.Updated));
            SendOk(ctx, b);
        }

        private void HandleDraftDelete(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            if (!_store.DeleteDraft(id, ctx.User.Id)) throw new ApiException(404, "no-draft", "Draft not found");
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        // ===================================================== media library

        /// <summary>Display name of a media owner, for the shared shelf.</summary>
        private string OwnerName(long id)
        {
            User u = _store.FindUser(id);
            if (u == null) return "";
            return u.DisplayName.Length > 0 ? u.DisplayName : u.Username;
        }

        private void HandleMedia(ApiCtx ctx)        {
            string kind = (GetQuery(ctx.Query, "kind") ?? "").Trim().ToLowerInvariant();
            if (kind != "audio" && kind != "video") kind = "";
            long userId = LongQuery(ctx, "user");
            User owner = userId > 0 ? RequireUser(userId) : null;
            if (owner != null && !CanViewProfile(ctx.User, owner))
                throw new ApiException(403, "private", "This profile is private");

            List<MediaItem> items = _store.MediaFor(owner == null ? 0 : owner.Id, kind);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            if (owner != null) b.Name("user").Raw(UserSummary(owner));
            b.Name("items").BeginArray();
            for (int i = 0; i < items.Count; i++)
            {
                MediaItem m = items[i];
                b.BeginObject()
                    .Prop("id", m.Id)
                    .Prop("kind", m.Kind)
                    .Prop("title", m.Title)
                    .Prop("artist", m.Artist)
                    .Prop("url", m.Url)
                    .Prop("size", m.Size)
                    .Prop("duration", m.Duration)
                    .Prop("created", Util.Iso(m.Created))
                    .Prop("owner", m.Owner)
                    .Prop("savedFrom", m.SavedFrom)
                    .Prop("description", m.Description)
                    .Prop("ownerName", OwnerName(m.Owner))
                    .Prop("mine", ctx.User != null && m.Owner == ctx.User.Id)
                    .EndObject();
            }
            b.EndArray();
            SendOk(ctx, b);
        }

        private void HandleMediaUpload(ApiCtx ctx)
        {
            string kind = BodyStr(ctx, "kind", "audio").Trim().ToLowerInvariant();
            if (kind != "audio" && kind != "video")
                throw new ApiException(400, "bad-kind", "Unknown media kind");

            int limit = kind == "video" ? _cfg.MaxVideoFiles : _cfg.MaxAudioFiles;
            if (_store.CountMedia(ctx.User.Id, kind) >= limit)
                throw new ApiException(400, "too-many-files",
                    "The " + kind + " library is full (" + limit + " files)");

            string fileName = Util.SingleLine(BodyStr(ctx, "fileName", ""), 160);
            if (fileName.Length == 0) throw new ApiException(400, "bad-file", "A file needs a name");
            string data = BodyStr(ctx, "data", "");
            if (data.Length == 0) throw new ApiException(400, "bad-file", "The file is empty");

            int maxKb = kind == "video" ? _cfg.MaxVideoKB : _cfg.MaxAudioKB;
            string err;
            string url = _media.SaveLibrary(data, fileName, kind, maxKb, out err);
            if (url == null)
            {
                if (err == "file-too-large")
                    throw new ApiException(400, "too-large", "File is larger than " + maxKb + " KB");
                throw new ApiException(400, err, "File could not be saved");
            }

            string mime;
            byte[] raw = Util.ParseDataUrl(data, out mime);
            long size = raw == null ? 0 : raw.Length;

            string title = Util.SingleLine(BodyStr(ctx, "title", ""), 120);
            if (title.Length == 0)
            {
                title = Path.GetFileNameWithoutExtension(fileName);
                if (title.Length == 0) title = fileName;
            }
            string artist = Util.SingleLine(BodyStr(ctx, "artist", ""), 120);
            int duration = (int)BodyLong(ctx, "duration", 0);

            MediaItem item = _store.AddMedia(ctx.User.Id, kind, title, artist, url, size, duration);
            Log.Info("DATA", "@" + ctx.User.Username + " uploaded " + kind + " #" + item.Id + " (" + size + " bytes)");

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("item").Raw(MediaJson(item, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleMediaEdit(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            MediaItem item = _store.FindMedia(id);
            if (item == null) throw new ApiException(404, "no-item", "Item not found");
            if (item.Owner != ctx.User.Id) throw new ApiException(403, "not-mine", "That is not your file");
            if (item.Kind == "game") throw new ApiException(400, "bad-kind", "Edit games from the games page");

            string title = ctx.Body.ContainsKey("title") ? BodyStr(ctx, "title", item.Title) : null;
            if (title != null && Util.SingleLine(title, 120).Length == 0)
                throw new ApiException(400, "bad-title", "A title cannot be empty");
            string artist = ctx.Body.ContainsKey("artist") ? BodyStr(ctx, "artist", item.Artist) : null;
            string description = ctx.Body.ContainsKey("description") ?
                BodyStr(ctx, "description", item.Description) : null;

            if (!_store.UpdateMedia(id, ctx.User.Id, title, artist, description))
                throw new ApiException(400, "failed", "Nothing was changed");

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("item").Raw(MediaJson(item, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleMediaDelete(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string url = _store.RemoveMedia(id, ctx.User.Id);
            if (url == null) throw new ApiException(404, "no-item", "Item not found");
            // the file may be referenced by people who saved the track to their shelf
            if (!string.IsNullOrEmpty(url) && !_store.IsMediaUrlUsed(url)) _media.Delete(url);
            Log.Info("DATA", "@" + ctx.User.Username + " deleted media #" + id);

            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        private void HandleMediaSave(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            MediaItem src = _store.FindMedia(id);
            if (src == null) throw new ApiException(404, "no-item", "Item not found");
            if (src.Owner == ctx.User.Id) throw new ApiException(400, "own-item", "That is already yours");

            int limit = src.Kind == "video" ? _cfg.MaxVideoFiles : _cfg.MaxAudioFiles;
            if (_store.CountMedia(ctx.User.Id, src.Kind) >= limit)
                throw new ApiException(400, "too-many-files",
                    "The " + src.Kind + " library is full (" + limit + " files)");

            MediaItem copy = _store.SaveMediaTo(id, ctx.User.Id);
            if (copy == null) throw new ApiException(400, "already-saved", "Already in your library");

            Log.Debug("DATA", "@" + ctx.User.Username + " saved media #" + id + " to the own shelf");
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("item").Raw(MediaJson(copy, ctx.User));
            SendOk(ctx, b);
        }

        // ============================================================ playlists

        private void HandlePlaylists(ApiCtx ctx)
        {
            long userId = LongQuery(ctx, "user");
            User owner = userId > 0 ? RequireUser(userId) : ctx.User;
            if (owner.Id != ctx.User.Id && !CanViewProfile(ctx.User, owner))
                throw new ApiException(403, "private", "This profile is private");

            List<Playlist> list = _store.PlaylistsFor(owner.Id);
            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("playlists").BeginArray();
            for (int i = 0; i < list.Count; i++)
            {
                Playlist p = list[i];
                b.BeginObject()
                    .Prop("id", p.Id)
                    .Prop("name", p.Name)
                    .Prop("count", p.Items.Count)
                    .Prop("mine", owner.Id == ctx.User.Id)
                    .Prop("created", Util.Iso(p.Created))
                    .Prop("updated", Util.Iso(p.Updated))
                    .EndObject();
            }
            b.EndArray();
            SendOk(ctx, b);
        }

        private void HandlePlaylist(ApiCtx ctx)
        {
            long id = LongQuery(ctx, "id");
            Playlist p = _store.FindPlaylist(id, ctx.User.Id);
            if (p == null) throw new ApiException(404, "no-playlist", "Playlist not found");

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Prop("id", p.Id).Prop("name", p.Name);
            b.Name("items").BeginArray();
            for (int i = 0; i < p.Items.Count; i++)
            {
                MediaItem m = _store.FindMedia(p.Items[i]);
                if (m == null) continue;
                b.Raw(MediaJson(m, ctx.User));
            }
            b.EndArray();
            SendOk(ctx, b);
        }

        private void HandlePlaylistSave(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string name = Util.SingleLine(BodyStr(ctx, "name", ""), 80);
            if (name.Length == 0) throw new ApiException(400, "bad-name", "A playlist needs a name");
            if (_store.PlaylistsFor(ctx.User.Id).Count >= 50 && id <= 0)
                throw new ApiException(400, "too-many-playlists", "Delete a playlist first");

            Playlist p = _store.SavePlaylist(id, ctx.User.Id, name, null);
            // SavePlaylist answers null when the id belongs to somebody else's
            // playlist; creating a copy under the caller's name instead would be
            // the wrong kind of helpful
            if (p == null) throw new ApiException(404, "no-playlist", "That playlist is not yours");
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("id", p.Id).Prop("name", p.Name).Prop("count", p.Items.Count);
            SendOk(ctx, b);
        }

        private void HandlePlaylistDelete(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            if (!_store.DeletePlaylist(id, ctx.User.Id)) throw new ApiException(404, "no-playlist", "Playlist not found");
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        private void HandlePlaylistItem(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            long mediaId = BodyLong(ctx, "media", 0);
            bool add = BodyBool(ctx, "add", true);
            if (add && _store.FindMedia(mediaId) == null)
                throw new ApiException(404, "no-item", "Item not found");
            if (!_store.PlaylistAddItem(id, ctx.User.Id, mediaId, add))
                throw new ApiException(404, "no-playlist", "Playlist not found");
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        private static string MediaJson(MediaItem m, User viewer)
        {
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject()
                .Prop("id", m.Id)
                .Prop("kind", m.Kind)
                .Prop("title", m.Title)
                .Prop("artist", m.Artist)
                .Prop("url", m.Url)
                .Prop("size", m.Size)
                .Prop("duration", m.Duration)
                .Prop("created", Util.Iso(m.Created))
                .Prop("owner", m.Owner)
                .Prop("savedFrom", m.SavedFrom)
                .Prop("description", m.Description)
                .Prop("mine", viewer != null && m.Owner == viewer.Id)
                .EndObject();
            return b.ToString();
        }

        // ============================================================ friends
        private void HandleFriends(ApiCtx ctx)
        {
            long id = LongQuery(ctx, "user");
            User target = id > 0 ? RequireUser(id) : ctx.User;
            if (!CanViewProfile(ctx.User, target)) throw new ApiException(403, "private", "This profile is private");
            if (target.Id != ctx.User.Id &&
                !Privacy.Allows(target, ctx.User, "friends", _store.AreFriends(ctx.User.Id, target.Id)))
                throw new ApiException(403, "friends-closed", "This user keeps their friend list private");

            List<User> friends = _store.FriendsOf(target.Id);
            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("user").Raw(UserSummary(target));
            b.Name("friends").BeginArray();
            for (int i = 0; i < friends.Count; i++) b.Raw(UserView(friends[i], ctx.User, false));
            b.EndArray();
            b.Prop("total", friends.Count);

            if (target.Id == ctx.User.Id)
            {
                b.Name("incoming").BeginArray();
                List<FriendLink> incoming = _store.PendingRequests(ctx.User.Id);
                for (int i = 0; i < incoming.Count; i++)
                {
                    User u = _store.FindUser(incoming[i].From);
                    if (u != null) b.Raw(UserView(u, ctx.User, false));
                }
                b.EndArray();
                b.Name("outgoing").BeginArray();
                List<FriendLink> outgoing = _store.OutgoingRequests(ctx.User.Id);
                for (int i = 0; i < outgoing.Count; i++)
                {
                    User u = _store.FindUser(outgoing[i].To);
                    if (u != null) b.Raw(UserView(u, ctx.User, false));
                }
                b.EndArray();
            }
            SendOk(ctx, b);
        }

        private void HandleFriendAction(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "user", 0);
            string action = BodyStr(ctx, "action", "").Trim().ToLowerInvariant();
            User target = RequireUser(id);
            if (target.Id == ctx.User.Id) throw new ApiException(400, "self", "That is you");

            string status = "";
            if (action == "request") status = _store.SendFriendRequest(ctx.User.Id, target.Id);
            else if (action == "accept")
            {
                if (!_store.AcceptFriend(target.Id, ctx.User.Id)) throw new ApiException(400, "no-request", "No pending request");
                status = "accepted";
            }
            else if (action == "decline")
            {
                if (!_store.DeclineFriend(target.Id, ctx.User.Id)) throw new ApiException(400, "no-request", "No pending request");
                status = "declined";
            }
            else if (action == "remove")
            {
                _store.RemoveFriend(ctx.User.Id, target.Id);
                status = "removed";
            }
            else if (action == "block")
            {
                _store.BlockUser(ctx.User.Id, target.Id);
                status = "blocked";
            }
            else if (action == "unblock")
            {
                _store.RemoveFriend(ctx.User.Id, target.Id);
                status = "unblocked";
            }
            else throw new ApiException(400, "bad-action", "Unknown friend action");

            if (status == "accepted" || status == "request")
            {
                GrantBadges(ctx.User);
                GrantBadges(target);
            }

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("status", status);
            b.Name("user").Raw(UserView(target, ctx.User, false));
            SendOk(ctx, b);
        }

        // =========================================================== messages

        /// <summary>
        /// The sticker catalogue: the built-in packs plus every uploaded pack this
        /// person may use (their own first, then the shared ones). Built-in ids are
        /// "faces/smile"; uploaded ones are "u&lt;pack&gt;/&lt;sticker&gt;", and the client
        /// only ever sees the finished url, so it needs no knowledge of the layout.
        /// </summary>
        private void HandleStickers(ApiCtx ctx)
        {
            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Prop("enabled", _cfg.StickersEnabled);
            b.Prop("customEnabled", _cfg.CustomStickers);
            b.Prop("vipOnly", _cfg.StickersVipOnly);
            b.Prop("canCreate", CanManageStickers(ctx.User));
            b.Prop("maxPacks", _cfg.StickerPacksPerUser);
            b.Prop("maxPerPack", _cfg.StickersPerPack);
            b.Prop("maxKb", _cfg.MaxStickerKB);
            b.Name("packs").BeginArray();
            StickerPack[] packs = Stickers.Packs;
            for (int i = 0; i < packs.Length; i++)
            {
                b.BeginObject();
                b.Prop("id", packs[i].Id);
                b.Prop("name", packs[i].Name);
                b.Name("stickers").BeginArray();
                for (int k = 0; k < packs[i].Stickers.Length; k++)
                {
                    string id = packs[i].Id + "/" + packs[i].Stickers[k];
                    b.BeginObject();
                    b.Prop("id", id);
                    b.Prop("url", Stickers.Url(id));
                    b.EndObject();
                }
                b.EndArray();
                b.EndObject();
            }
            // uploaded packs
            List<StickerPackRec> mine = _store.StickerPacksFor(ctx.User.Id);
            for (int i = 0; i < mine.Count; i++)
            {
                StickerPackRec p = mine[i];
                b.BeginObject();
                b.Prop("id", "u" + p.Id.ToString(CultureInfo.InvariantCulture));
                b.Prop("name", p.Name);
                b.Prop("mine", p.Owner == ctx.User.Id);
                b.Prop("shared", p.Shared);
                b.Prop("owner", p.Owner);
                b.Name("stickers").BeginArray();
                List<StickerRec> list = _store.StickersOf(p.Id);
                for (int k = 0; k < list.Count; k++)
                {
                    b.BeginObject();
                    b.Prop("id", Stickers.CustomId(p.Id, list[k].Id));
                    b.Prop("url", list[k].File);
                    b.EndObject();
                }
                b.EndArray();
                b.EndObject();
            }
            b.EndArray();
            SendOk(ctx, b);
        }

        /// <summary>
        /// Whether this person may create packs at all. VIP is the gate (that is the
        /// point of the feature being a perk), an administrator always may, and the
        /// site switch can open it to everybody.
        /// </summary>
        private bool CanManageStickers(User u)
        {
            if (u == null || !_cfg.CustomStickers) return false;
            if (!_cfg.StickersVipOnly) return true;
            return u.Vip || u.Role == "admin";
        }

        private void RequireStickerAuthor(ApiCtx ctx)
        {
            if (!_cfg.CustomStickers) throw new ApiException(403, "stickers-off", "Custom sticker packs are disabled");
            if (!CanManageStickers(ctx.User))
                throw new ApiException(403, "vip-only", "Only VIP members can make sticker packs");
        }

        private void HandleStickerPackCreate(ApiCtx ctx)
        {
            RequireStickerAuthor(ctx);
            string error;
            StickerPackRec p = _store.CreateStickerPack(ctx.User.Id, BodyStr(ctx, "name", ""),
                _cfg.StickerPacksPerUser, out error);
            if (p == null)
            {
                if (error == "too-many-packs")
                    throw new ApiException(400, "too-many-packs", "You already have " + _cfg.StickerPacksPerUser + " packs");
                throw new ApiException(400, error, "Give the pack a name");
            }
            Log.Info("STICKERS", "@" + ctx.User.Username + " created pack #" + p.Id + " \"" + p.Name + "\"");
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("id", "u" + p.Id.ToString(CultureInfo.InvariantCulture));
            b.Prop("name", p.Name);
            b.Prop("mine", true);
            b.Prop("shared", false);
            SendOk(ctx, b);
        }

        private void HandleStickerPackUpdate(ApiCtx ctx)
        {
            RequireStickerAuthor(ctx);
            long id = ParsePackId(BodyStr(ctx, "id", ""));
            if (id <= 0) throw new ApiException(400, "bad-pack", "Unknown pack");
            bool changed = false;
            if (ctx.Body.ContainsKey("name"))
                changed = _store.RenameStickerPack(id, ctx.User.Id, BodyStr(ctx, "name", ""));
            if (ctx.Body.ContainsKey("shared"))
                changed = _store.SetStickerPackShared(id, ctx.User.Id, BodyBool(ctx, "shared", false)) || changed;
            if (!changed) throw new ApiException(404, "no-pack", "That pack is not yours");
            StickerPackRec p = _store.FindStickerPack(id);
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("id", "u" + id.ToString(CultureInfo.InvariantCulture));
            b.Prop("name", p == null ? "" : p.Name);
            b.Prop("shared", p != null && p.Shared);
            SendOk(ctx, b);
        }

        private void HandleStickerPackDelete(ApiCtx ctx)
        {
            RequireStickerAuthor(ctx);
            long id = ParsePackId(BodyStr(ctx, "id", ""));
            if (id <= 0) throw new ApiException(400, "bad-pack", "Unknown pack");
            List<string> files = new List<string>();
            if (!_store.DeleteStickerPack(id, ctx.User.Id, files))
                throw new ApiException(404, "no-pack", "That pack is not yours");
            for (int i = 0; i < files.Count; i++) _media.Delete(files[i]);
            Log.Info("STICKERS", "@" + ctx.User.Username + " deleted pack #" + id);
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("removed", files.Count);
            SendOk(ctx, b);
        }

        private void HandleStickerAdd(ApiCtx ctx)
        {
            RequireStickerAuthor(ctx);
            long packId = ParsePackId(BodyStr(ctx, "pack", ""));
            if (packId <= 0) throw new ApiException(400, "bad-pack", "Unknown pack");
            string data = BodyStr(ctx, "image", "");
            if (string.IsNullOrEmpty(data)) throw new ApiException(400, "empty", "Pick an image");

            string error;
            string url = _media.SaveDataUrl(data, "sticker", _cfg.MaxStickerKB, out error);
            if (url == null)
            {
                string text = error == "image-too-large"
                    ? "That sticker is bigger than " + _cfg.MaxStickerKB + " KB"
                    : "Only PNG, JPEG, GIF or WebP stickers are accepted";
                throw new ApiException(400, error, text);
            }
            StickerRec s = _store.AddSticker(packId, ctx.User.Id, url, _cfg.StickersPerPack, out error);
            if (s == null)
            {
                // the picture was already written; a rejected sticker must not leave a file
                _media.Delete(url);
                if (error == "pack-full")
                    throw new ApiException(400, "pack-full", "A pack holds at most " + _cfg.StickersPerPack + " stickers");
                throw new ApiException(404, "no-pack", "That pack is not yours");
            }
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("id", Stickers.CustomId(packId, s.Id));
            b.Prop("url", s.File);
            SendOk(ctx, b);
        }

        private void HandleStickerRemove(ApiCtx ctx)
        {
            RequireStickerAuthor(ctx);
            long packId, stickerId;
            if (!Stickers.ParseCustom(BodyStr(ctx, "id", ""), out packId, out stickerId))
                throw new ApiException(400, "bad-sticker", "Unknown sticker");
            string file;
            if (!_store.RemoveSticker(packId, stickerId, ctx.User.Id, out file))
                throw new ApiException(404, "no-sticker", "That sticker is not yours");
            _media.Delete(file);
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            b.Prop("ok", true);
            SendOk(ctx, b);
        }

        /// <summary>Accepts "u12" or "12" - the client sends whichever it has.</summary>
        private static long ParsePackId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return 0;
            string v = raw.Trim().ToLowerInvariant();
            if (v.Length > 0 && v[0] == 'u') v = v.Substring(1);
            long id;
            if (!long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) return 0;
            return id > 0 ? id : 0;
        }

        private void HandleThreads(ApiCtx ctx)
        {
            List<ThreadInfo> threads = _store.ThreadsFor(ctx.User.Id);
            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("threads").BeginArray();
            for (int i = 0; i < threads.Count; i++) b.Raw(ThreadView(threads[i], ctx.User));
            b.EndArray();
            b.Prop("unread", _store.UnreadMessages(ctx.User.Id));
            SendOk(ctx, b);
        }

        private void HandleMessages(ApiCtx ctx)
        {
            RequireMethod(ctx.Req.Method, "GET");
            long id = LongQuery(ctx, "with");
            User other = RequireUser(id);
            if (_store.IsBlocked(other.Id, ctx.User.Id) || _store.IsBlocked(ctx.User.Id, other.Id))
                throw new ApiException(403, "blocked", "This conversation is blocked");

            int limit = LimitParam(ctx, 40, 100);
            long before = LongQuery(ctx, "before");
            // remember where the unread block starts before it is marked read
            long firstUnread = 0;
            // `messagesPerThread` was parsed from config.ini and never read: this
            // literal is what the setting always meant
            int scanCap = _cfg.MessagesPerThread > 0 ? _cfg.MessagesPerThread : 200;
            List<Message> all = _store.Conversation(ctx.User.Id, other.Id, 0, scanCap);
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Message m = all[i];
                if (m.To == ctx.User.Id && !m.Read) { firstUnread = m.Id; break; }
            }

            List<Message> messages = _store.Conversation(ctx.User.Id, other.Id, before, limit + 1);
            bool hasMore = messages.Count > limit;
            if (hasMore) messages.RemoveAt(messages.Count - 1);
            long next = messages.Count == 0 ? 0 : messages[messages.Count - 1].Id;
            _store.MarkThreadRead(ctx.User.Id, other.Id);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("other").Raw(UserSummary(other));
            b.Name("messages").BeginArray();
            for (int i = messages.Count - 1; i >= 0; i--) b.Raw(MessageView(messages[i], ctx.User));
            b.EndArray();
            b.Prop("hasMore", hasMore);
            b.Prop("next", next);
            b.Prop("unreadFrom", firstUnread);
            // the thread was just marked read, so hand back the new counter too
            b.Prop("unreadMessages", _store.UnreadMessages(ctx.User.Id));
            // the pinned bar above the conversation
            List<Message> pinned = _store.PinnedMessages(ctx.User.Id, other.Id, 3);
            b.Name("pinned").BeginArray();
            for (int i = 0; i < pinned.Count; i++) b.Raw(MessageView(pinned[i], ctx.User));
            b.EndArray();
            // what this conversation has waiting for its hour, so the strip above the
            // composer is right without a second request on every poll
            List<ScheduledMessage> waiting = _store.ScheduledMessagesFor(ctx.User.Id, other.Id);
            b.Name("scheduled").BeginArray();
            for (int i = 0; i < waiting.Count; i++) b.Raw(ScheduledView(waiting[i]));
            b.EndArray();
            b.Prop("rev", _store.ConversationRev(ctx.User.Id, other.Id));
            SendOk(ctx, b);
        }

        private void HandleMessageSend(ApiCtx ctx)
        {
            long to = BodyLong(ctx, "to", 0);
            User target = RequireUser(to);
            if (!CanMessageUser(ctx.User, target)) throw new ApiException(403, "cannot-message", "You cannot message this user");
            if (ctx.User.MutedUntil != DateTime.MinValue && ctx.User.MutedUntil > DateTime.UtcNow)
                throw new ApiException(403, "muted", string.IsNullOrEmpty(ctx.User.MuteReason)
                    ? "You are muted in chat until " + Util.Iso(ctx.User.MutedUntil)
                    : "You are muted in chat: " + ctx.User.MuteReason);
            if (!Allow(ctx.User.Id, "message", _cfg.MessagesPerMin, 60))
                throw new ApiException(429, "slow-down", "You are sending messages too fast");
            string text = Util.CleanText(BodyStr(ctx, "body", ""), _cfg.MaxMessageLength);
            string imageData = BodyStr(ctx, "image", "");
            // an album: up to 6 pictures in one message, sent as `images`
            List<object> albumRaw = Json.Get(ctx.Body, "images") as List<object>;
            List<string> albumData = new List<string>();
            if (albumRaw != null)
            {
                for (int i = 0; i < albumRaw.Count && albumData.Count < 6; i++)
                {
                    string one = albumRaw[i] as string ?? "";
                    if (!string.IsNullOrEmpty(one)) albumData.Add(one);
                }
            }
            if (albumData.Count > 0) imageData = "";
            string audioData = BodyStr(ctx, "audio", "");
            string videoData = BodyStr(ctx, "video", "");
            string fileData = BodyStr(ctx, "file", "");
            // a sticker is an id from the catalogue (built-in or an uploaded pack),
            // never an upload itself, so a message stays a few bytes
            string rawSticker = BodyStr(ctx, "sticker", "");
            string sticker = _cfg.StickersEnabled && rawSticker.Length > 0
                ? _store.ResolveSticker(rawSticker, ctx.User.Id) : "";
            if (rawSticker.Length > 0 && sticker.Length == 0)
                throw new ApiException(400, "bad-sticker", "That sticker does not exist");
            string fileName = Util.SingleLine(BodyStr(ctx, "fileName", ""), 120);
            int audioSec = (int)BodyLong(ctx, "audioSec", 0);
            long replyTo = BodyLong(ctx, "replyTo", 0);
            if (text.Length == 0 && string.IsNullOrEmpty(imageData) && albumData.Count == 0 &&
                string.IsNullOrEmpty(audioData) && string.IsNullOrEmpty(fileData) &&
                string.IsNullOrEmpty(videoData) && sticker.Length == 0)
                throw new ApiException(400, "empty", "Write something first");

            // The quote is checked before anything is written to disk. It used to be
            // checked at the very end, after the picture, the voice note, the clip and
            // the attachment were all saved, so a bad reply id answered 400 and left
            // four orphan files behind - the album branch rolled back, the rest did not.
            if (replyTo > 0)
            {
                Message quoted = _store.FindMessage(replyTo);
                if (quoted == null || (quoted.From != ctx.User.Id && quoted.To != ctx.User.Id))
                    throw new ApiException(400, "bad-reply", "The quoted message is not part of this conversation");
            }

            string image = "";
            string images = "";
            if (albumData.Count > 0)
            {
                List<string> saved = new List<string>();
                for (int i = 0; i < albumData.Count; i++)
                {
                    string err;
                    string url = _media.SaveDataUrl(albumData[i], "message", _cfg.MaxMessageImageKB, out err);
                    if (url == null)
                    {
                        // roll back what we already wrote so a bad picture leaves nothing behind
                        for (int k = 0; k < saved.Count; k++) _media.Delete(saved[k]);
                        throw new ApiException(400, err, "Image could not be saved");
                    }
                    saved.Add(url);
                }
                image = saved[0];
                if (saved.Count > 1)
                {
                    List<string> rest = saved.GetRange(1, saved.Count - 1);
                    images = string.Join("\n", rest.ToArray());
                }
            }
            else if (!string.IsNullOrEmpty(imageData))
            {
                string err;
                image = _media.SaveDataUrl(imageData, "message", _cfg.MaxMessageImageKB, out err);
                if (image == null) throw new ApiException(400, err, "Image could not be saved");
            }

            string audio = "";
            if (!string.IsNullOrEmpty(audioData))
            {
                if (audioSec < 0) audioSec = 0;
                if (audioSec > _cfg.MaxVoiceSec)
                    throw new ApiException(400, "voice-too-long", "Voice message is too long");
                string err;
                audio = _media.SaveDataUrl(audioData, "voice", _cfg.MaxVoiceKB, out err);
                if (audio == null) throw new ApiException(400, err, "Voice message could not be saved");
                if (audioSec == 0) audioSec = 1;
            }
            string video = "";
            if (!string.IsNullOrEmpty(videoData))
            {
                string err;
                video = _media.SaveDataUrl(videoData, "messagevideo", _cfg.MaxMessageVideoKB, out err);
                if (video == null)
                {
                    if (err == "image-too-large")
                        throw new ApiException(400, "too-large", "Clip is larger than " + _cfg.MaxMessageVideoKB + " KB");
                    throw new ApiException(400, err, "That clip format is not supported");
                }
            }
            string fileUrl = "";
            long fileSize = 0;
            if (!string.IsNullOrEmpty(fileData))
            {
                if (fileName.Length == 0) throw new ApiException(400, "bad-file", "A file needs a name");
                string err;
                fileUrl = _media.SaveFile(fileData, fileName, _cfg.MaxFileKB, out err);
                if (fileUrl == null) throw new ApiException(400, err, "File could not be saved");
                string fileMime;
                byte[] raw = Util.ParseDataUrl(fileData, out fileMime);
                fileSize = raw == null ? 0 : raw.Length;
            }

            Message m = _store.CreateMessage(ctx.User.Id, target.Id, text, image, images, audio, audioSec, replyTo, 0,
                fileUrl, fileUrl.Length == 0 ? "" : fileName, fileSize, video, sticker);
            TypingRegistry.Clear(ctx.User.Id, target.Id);
            ctx.User.LastMessageAt = DateTime.UtcNow;
            _store.MarkUserDirty(ctx.User);
            _stats.OnMessage();
            NotifyMessageOnce(target.Id, ctx.User.Id, m.Id);
            GrantBadges(ctx.User);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("message").Raw(MessageView(m, ctx.User));
            SendOk(ctx, b);
        }

        private void NotifyMessageOnce(long to, long from, long messageId)
        {
            // one notification per conversation per 10 minutes is enough noise
            List<Notification> recent = _store.NotificationsFor(to, 0, 30);
            DateTime cutoff = DateTime.UtcNow.AddMinutes(-10);
            for (int i = 0; i < recent.Count; i++)
            {
                Notification n = recent[i];
                if (n.Type == "message" && n.Actor == from && n.Created >= cutoff) return;
            }
            _store.Notify(to, from, "message", "sent you a message", "#/im/" + from);
        }

        // ================================================== scheduled messages

        /// <summary>
        /// Saves a message for later instead of sending it now. Everything the send
        /// path checks is checked here as well - privacy, blocks, the mute, the
        /// length - because a message that may not be sent now may not be sent at
        /// 21:00 either. Only the clock differs: the row waits in scheduled.json and
        /// the dispatcher hands it to the same code later.
        /// </summary>
        private void HandleMessageSchedule(ApiCtx ctx)
        {
            long to = BodyLong(ctx, "to", 0);
            User target = RequireUser(to);
            if (!CanMessageUser(ctx.User, target)) throw new ApiException(403, "cannot-message", "You cannot message this user");
            if (ctx.User.MutedUntil != DateTime.MinValue && ctx.User.MutedUntil > DateTime.UtcNow)
                throw new ApiException(403, "muted", string.IsNullOrEmpty(ctx.User.MuteReason)
                    ? "You are muted in chat until " + Util.Iso(ctx.User.MutedUntil)
                    : "You are muted in chat: " + ctx.User.MuteReason);

            string text = Util.CleanText(BodyStr(ctx, "body", ""), _cfg.MaxMessageLength);
            if (text.Length == 0) throw new ApiException(400, "empty", "Write something first");

            DateTime sendAt = Util.ParseIso(BodyStr(ctx, "sendAt", ""), DateTime.MinValue);
            if (sendAt == DateTime.MinValue)
                throw new ApiException(400, "bad-time", "Pick a date and time for this message");
            DateTime now = DateTime.UtcNow;
            if (sendAt <= now)
                throw new ApiException(400, "schedule-past", "That time has already passed");
            if (sendAt > now.AddDays(_cfg.ScheduleMaxDays))
                throw new ApiException(400, "schedule-far", "You can schedule up to " + _cfg.ScheduleMaxDays + " days ahead");

            long replyTo = BodyLong(ctx, "replyTo", 0);
            if (replyTo > 0)
            {
                Message quoted = _store.FindMessage(replyTo);
                if (quoted == null || (quoted.From != ctx.User.Id && quoted.To != ctx.User.Id))
                    throw new ApiException(400, "bad-reply", "The quoted message is not part of this conversation");
            }

            // The pending cap is the only rate limit here. A waiting row costs
            // nothing until it fires and cancelling is free, so a per-minute window
            // would only stop somebody from filling their own cap.
            if (_store.CountScheduledMessages(ctx.User.Id) >= _cfg.ScheduleMaxPerUser)
                throw new ApiException(400, "schedule-full",
                    "You already have " + _cfg.ScheduleMaxPerUser + " messages waiting; send or cancel one first");

            ScheduledMessage s = _store.ScheduleMessage(ctx.User.Id, target.Id, text, replyTo, sendAt);
            Log.Debug("MSG", "@" + ctx.User.Username + " scheduled message #" + s.Id + " for " + Util.Iso(sendAt));

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("message").Raw(ScheduledView(s));
            SendOk(ctx, b);
        }

        /// <summary>The caller's own waiting messages, soonest first, with the recipient.</summary>
        private void HandleScheduledList(ApiCtx ctx)
        {
            List<ScheduledMessage> list = _store.ScheduledMessagesFor(ctx.User.Id);
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("scheduled").BeginArray();
            for (int i = 0; i < list.Count; i++) b.Raw(ScheduledView(list[i]));
            b.EndArray();
            b.Prop("max", _cfg.ScheduleMaxPerUser);
            b.Prop("maxDays", _cfg.ScheduleMaxDays);
            SendOk(ctx, b);
        }

        private void HandleScheduledCancel(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            if (!_store.CancelScheduledMessage(id, ctx.User.Id))
                throw new ApiException(404, "no-schedule", "That scheduled message is not yours");
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("id", id);
            SendOk(ctx, b);
        }

        /// <summary>"Send it now" from the waiting list: the same delivery, just early.</summary>
        private void HandleScheduledNow(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            ScheduledMessage found = null;
            List<ScheduledMessage> mine = _store.ScheduledMessagesFor(ctx.User.Id);
            for (int i = 0; i < mine.Count; i++) if (mine[i].Id == id) found = mine[i];
            if (found == null) throw new ApiException(404, "no-schedule", "That scheduled message is not yours");

            Message m = DeliverScheduled(found);
            if (m == null) throw new ApiException(403, "cannot-send", "That message can no longer be sent");
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("message").Raw(MessageView(m, ctx.User));
            SendOk(ctx, b);
        }

        /// <summary>
        /// Turns one waiting row into a real message. Returns null when it cannot be
        /// delivered any more; a permanent refusal drops the row and tells the
        /// sender, because a scheduled message that silently never arrives is worse
        /// than an error at the moment it was written.
        /// </summary>
        private Message DeliverScheduled(ScheduledMessage s)
        {
            User from = _store.FindUser(s.From);
            User to = _store.FindUser(s.To);
            string why = "";
            if (from == null || from.Deleted) why = "the sender no longer exists";
            else if (to == null || to.Deleted || to.Banned) why = "the recipient is gone";
            else if (!CanMessageUser(from, to)) why = "you can no longer message @" + to.Username;
            else if (from.MutedUntil != DateTime.MinValue && from.MutedUntil > DateTime.UtcNow) why = "you are muted in chat";

            if (why.Length > 0)
            {
                _store.RemoveScheduledMessage(s.Id);
                if (from != null && !from.Deleted)
                    _store.Notify(from.Id, 0, "system", "A message you scheduled was not sent: " + why, "#/im/" + s.To);
                Log.Warn("MSG", "scheduled message #" + s.Id + " dropped: " + why);
                return null;
            }

            Message m;
            try
            {
                // the row and the message change in one lock, so a "send now" that
                // lands on the same second as this tick cannot deliver it twice
                m = _store.DeliverScheduledMessage(s.Id);
            }
            catch (Exception ex)
            {
                // a read-only store is the one case where the row has to survive: the
                // disk gets fixed and the message still goes out afterwards, late
                Log.Debug("MSG", "scheduled message #" + s.Id + " waits: " + ex.Message);
                return null;
            }
            if (m == null) return null;   // already sent or cancelled by now

            from.LastMessageAt = DateTime.UtcNow;
            _store.MarkUserDirty(from);
            _stats.OnMessage();
            NotifyMessageOnce(to.Id, from.Id, m.Id);
            GrantBadges(from);
            Log.Info("MSG", "scheduled message #" + s.Id + " delivered to @" + to.Username);
            return m;
        }

        /// <summary>
        /// Sends everything whose hour has come, through the same path as a message
        /// typed by hand: the recipient gets the notification, the unread counter and
        /// the long-poll wake-up. Wired into the supervisor loop, so a message
        /// scheduled for 21:00 goes out at 21:00 with nobody looking, and anything
        /// that came due while the server was down goes out on the first pass.
        /// </summary>
        public void DispatchScheduledMessages()
        {
            List<ScheduledMessage> due = _store.DueScheduledMessages();
            for (int i = 0; i < due.Count; i++)
            {
                try { DeliverScheduled(due[i]); }
                catch (Exception ex) { Log.Error("MSG", "scheduled dispatch: " + ex.Message); }
            }
        }

        private void HandleMessageRead(ApiCtx ctx)
        {
            long with = BodyLong(ctx, "with", 0);
            _store.MarkThreadRead(ctx.User.Id, with);
            TypingRegistry.Clear(ctx.User.Id, with);
            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("unread", _store.UnreadMessages(ctx.User.Id));
            SendOk(ctx, b);
        }

        private void HandleMessageTyping(ApiCtx ctx)
        {
            long to = BodyLong(ctx, "to", 0);
            User target = RequireUser(to);
            if (target.Id == ctx.User.Id) throw new ApiException(400, "self", "That is you");
            TypingRegistry.Touch(ctx.User.Id, target.Id);
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            b.Prop("ok", true);
            SendOk(ctx, b);
        }

        /// <summary>
        /// Long poll for one conversation: answers as soon as a message newer than
        /// `after` arrives, the peer starts or stops typing, or the read state of
        /// our last message changes. Everything else is a short wait.
        /// </summary>
        private void HandleMessagesWait(ApiCtx ctx)
        {
            long with = LongQuery(ctx, "with");
            User other = RequireUser(with);
            if (_store.IsBlocked(other.Id, ctx.User.Id) || _store.IsBlocked(ctx.User.Id, other.Id))
                throw new ApiException(403, "blocked", "This conversation is blocked");

            long after = LongQuery(ctx, "after");
            int timeout = _cfg.NotifyWaitSec;
            string raw = GetQuery(ctx.Query, "timeout");
            if (!string.IsNullOrEmpty(raw))
            {
                int parsed;
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) timeout = parsed;
            }
            if (timeout < 1) timeout = 1;
            if (timeout > 25) timeout = 25;
            if (!_cfg.LiveNotifications) timeout = 1;

            if (!EnterWait())
            {
                // too many parked waits right now: answer at once and let the
                // client back off, instead of queueing another blocked thread
                JsonBuilder bb = new JsonBuilder(256);
                bb.BeginObject();
                bb.Name("messages").BeginArray().EndArray();
                bb.Prop("latest", _store.LastMessageId(ctx.User.Id, other.Id));
                bb.Prop("typing", false);
                bb.Prop("read", _store.LastMineRead(ctx.User.Id, other.Id));
                bb.Prop("unread", _store.UnreadMessages(ctx.User.Id));
                bb.Prop("live", _cfg.LiveNotifications);
                bb.Prop("busy", true);
                SendOk(ctx, bb);
                return;
            }

            bool typingAtStart;
            bool readAtStart;
            long revAtStart;
            List<Message> fresh;
            try
            {
                typingAtStart = TypingRegistry.IsTyping(other.Id, ctx.User.Id);
                readAtStart = _store.LastMineRead(ctx.User.Id, other.Id);
                revAtStart = _store.ConversationRev(ctx.User.Id, other.Id);
                DateTime until = DateTime.UtcNow.AddSeconds(timeout);
                fresh = new List<Message>();

                while (true)
                {
                    if (_store.LastMessageId(ctx.User.Id, other.Id) > after)
                    {
                        fresh = _store.MessagesAfter(ctx.User.Id, other.Id, after, 50);
                        if (fresh.Count > 0) break;
                    }
                    // a revoke or a pin edited a message we already have
                    if (_store.ConversationRev(ctx.User.Id, other.Id) != revAtStart) break;
                    bool typing = TypingRegistry.IsTyping(other.Id, ctx.User.Id);
                    bool read = _store.LastMineRead(ctx.User.Id, other.Id);
                    if (typing != typingAtStart || read != readAtStart) break;
                    if (DateTime.UtcNow >= until) break;
                    Thread.Sleep(300);
                }
            }
            finally
            {
                ExitWait();
            }

            // newest first from the store, oldest first for the client
            if (fresh.Count > 1) fresh.Reverse();
            if (fresh.Count > 0) _store.MarkThreadRead(ctx.User.Id, other.Id);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("messages").BeginArray();
            for (int i = 0; i < fresh.Count; i++) b.Raw(MessageView(fresh[i], ctx.User));
            b.EndArray();
            b.Prop("latest", _store.LastMessageId(ctx.User.Id, other.Id));
            b.Prop("typing", TypingRegistry.IsTyping(other.Id, ctx.User.Id));
            b.Prop("read", _store.LastMineRead(ctx.User.Id, other.Id));
            DateTime readUpTo = _store.ReadUpTo(ctx.User.Id, other.Id);
            b.Prop("readUpTo", readUpTo == DateTime.MinValue ? "" : Util.Iso(readUpTo));
            b.Prop("unread", _store.UnreadMessages(ctx.User.Id));
            b.Prop("live", _cfg.LiveNotifications);
            // the client reloads the thread when this moved: a revoke or a pin
            // changed a message it already has
            b.Prop("rev", _store.ConversationRev(ctx.User.Id, other.Id));
            SendOk(ctx, b);
        }

        private void HandleMessageForward(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            long to = BodyLong(ctx, "to", 0);
            Message original = _store.FindMessage(id);
            if (original == null) throw new ApiException(404, "no-message", "Message not found");
            // only someone who can see the message may forward it
            if (original.From != ctx.User.Id && original.To != ctx.User.Id)
                throw new ApiException(403, "forbidden", "You cannot forward this message");
            if (original.From == ctx.User.Id && original.DeletedByFrom)
                throw new ApiException(404, "no-message", "Message not found");
            if (original.To == ctx.User.Id && original.DeletedByTo)
                throw new ApiException(404, "no-message", "Message not found");

            User target = RequireUser(to);
            if (target.Id == ctx.User.Id) throw new ApiException(400, "self", "You cannot forward to yourself");
            if (!CanMessageUser(ctx.User, target))
                throw new ApiException(403, "cannot-message", "You cannot message this user");
            if (!Allow(ctx.User.Id, "message", _cfg.MessagesPerMin, 60))
                throw new ApiException(429, "slow-down", "You are sending messages too fast");

            // media is copied so the two messages never share a file on disk
            string image = string.IsNullOrEmpty(original.Image) ? "" : _media.Duplicate(original.Image);
            string images = "";
            if (!string.IsNullOrEmpty(original.Images))
            {
                string[] parts = original.Images.Split('\n');
                List<string> copies = new List<string>();
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i].Trim().Length == 0) continue;
                    string copy = _media.Duplicate(parts[i].Trim());
                    if (!string.IsNullOrEmpty(copy)) copies.Add(copy);
                }
                images = string.Join("\n", copies.ToArray());
            }
            string audio = string.IsNullOrEmpty(original.Audio) ? "" : _media.Duplicate(original.Audio);
            string file = string.IsNullOrEmpty(original.FileUrl) ? "" : _media.Duplicate(original.FileUrl);
            long author = original.ForwardedFrom > 0 ? original.ForwardedFrom : original.From;

            Message m = _store.CreateMessage(ctx.User.Id, target.Id, original.Body, image, images, audio,
                original.AudioSec, 0, author, file, original.FileName, original.FileSize, "", original.Sticker);
            ctx.User.LastMessageAt = DateTime.UtcNow;
            _store.MarkUserDirty(ctx.User);
            _stats.OnMessage();
            NotifyMessageOnce(target.Id, ctx.User.Id, m.Id);
            GrantBadges(ctx.User);
            Log.Debug("DATA", "message #" + id + " forwarded to #" + target.Id + " by @" + ctx.User.Username);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("message").Raw(MessageView(m, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleMessageReact(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            string emoji = BodyStr(ctx, "emoji", "").Trim();
            if (!Reactions.IsAllowed(emoji))
                throw new ApiException(400, "bad-emoji", "That reaction is not supported");
            Message m = _store.ReactMessage(id, ctx.User.Id, emoji);
            if (m == null) throw new ApiException(404, "no-message", "Message not found");

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("message").Raw(MessageView(m, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleMessageSearch(ApiCtx ctx)
        {
            string q = GetQuery(ctx.Query, "q");
            if (string.IsNullOrEmpty(q) || q.Trim().Length < 2)
                throw new ApiException(400, "bad-query", "Type at least two characters");
            long with = LongQuery(ctx, "with");
            int limit = LimitParam(ctx, 30, 100);
            List<Message> found = _store.SearchMessages(ctx.User.Id, with, q, limit);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("results").BeginArray();
            for (int i = 0; i < found.Count; i++)
            {
                Message m = found[i];
                long peerId = m.From == ctx.User.Id ? m.To : m.From;
                b.BeginObject();
                b.Name("message").Raw(MessageView(m, ctx.User));
                b.Name("peer").Raw(UserSummary(_store.FindUser(peerId)));
                b.EndObject();
            }
            b.EndArray();
            b.Prop("total", found.Count);
            SendOk(ctx, b);
        }

        private void HandleMessageDelete(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Message m = _store.FindMessage(id);
            if (m == null) throw new ApiException(404, "no-message", "Message not found");
            string image = m.Image;
            string images = m.Images;
            string audio = m.Audio;
            string file = m.FileUrl;
            if (!_store.DeleteMessage(id, ctx.User.Id)) throw new ApiException(404, "no-message", "Message not found");
            // the file only goes away once both sides dropped the message
            if (m.DeletedByFrom && m.DeletedByTo)
            {
                if (!string.IsNullOrEmpty(image)) _media.Delete(image);
                if (!string.IsNullOrEmpty(images))
                {
                    string[] parts = images.Split('\n');
                    for (int i = 0; i < parts.Length; i++)
                        if (parts[i].Trim().Length > 0) _media.Delete(parts[i].Trim());
                }
                if (!string.IsNullOrEmpty(audio)) _media.Delete(audio);
                if (!string.IsNullOrEmpty(file)) _media.Delete(file);
            }
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            SendOk(ctx, b);
        }

        /// <summary>
        /// Takes a message back for both sides. The window and the ownership are
        /// checked in the store, so the same rules apply to the API and the CLI.
        /// </summary>
        private void HandleMessageRevoke(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Message m = _store.FindMessage(id);
            if (m == null) throw new ApiException(404, "no-message", "Message not found");

            string image = m.Image;
            string images = m.Images;
            string audio = m.Audio;
            string file = m.FileUrl;
            string video = m.Video;

            string result = _store.RevokeMessage(id, ctx.User.Id, _cfg.MessageRevokeMin);
            if (result == "not-found") throw new ApiException(404, "no-message", "Message not found");
            if (result == "not-mine") throw new ApiException(403, "not-mine", "That is not your message");
            if (result == "already") throw new ApiException(400, "already-revoked", "That message is already taken back");
            if (result == "too-late")
                throw new ApiException(400, "too-late",
                    "Messages can only be taken back within " + _cfg.MessageRevokeMin + " minutes");

            // the files are gone for everybody, so they go now
            if (!string.IsNullOrEmpty(image)) _media.Delete(image);
            if (!string.IsNullOrEmpty(images))
            {
                string[] parts = images.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                    if (parts[i].Trim().Length > 0) _media.Delete(parts[i].Trim());
            }
            if (!string.IsNullOrEmpty(audio)) _media.Delete(audio);
            if (!string.IsNullOrEmpty(file)) _media.Delete(file);
            if (!string.IsNullOrEmpty(video)) _media.Delete(video);
            Log.Info("MSG", "@" + ctx.User.Username + " took back message #" + id);

            // the other side is watching the long poll, so it sees the tombstone now
            long other = m.From == ctx.User.Id ? m.To : m.From;
            _store.BumpConversation(ctx.User.Id, other);

            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Name("message").Raw(MessageView(m, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleMessagePin(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Message m = _store.FindMessage(id);
            if (m == null) throw new ApiException(404, "no-message", "Message not found");
            if (m.From != ctx.User.Id && m.To != ctx.User.Id)
                throw new ApiException(403, "not-yours", "That message is not in your conversation");
            if (m.Revoked) throw new ApiException(400, "revoked", "A taken-back message cannot be pinned");

            bool pinned = BodyBool(ctx, "on", true);
            if (!_store.PinMessage(id, ctx.User.Id, pinned))
                throw new ApiException(404, "no-message", "Message not found");

            long other = m.From == ctx.User.Id ? m.To : m.From;
            _store.BumpConversation(ctx.User.Id, other);
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("pinned", pinned);
            SendOk(ctx, b);
        }

        // ====================================================== notifications
        private void HandleNotifications(ApiCtx ctx)
        {
            int limit = LimitParam(ctx, 30, 100);
            long before = LongQuery(ctx, "before");
            List<Notification> list = _store.NotificationsFor(ctx.User.Id, before, limit + 1);
            bool hasMore = list.Count > limit;
            if (hasMore) list.RemoveAt(list.Count - 1);

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("notifications").BeginArray();
            for (int i = 0; i < list.Count; i++) b.Raw(NotificationView(list[i], ctx.User));
            b.EndArray();
            AppendCounters(b, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", list.Count == 0 ? 0 : list[list.Count - 1].Id);
            SendOk(ctx, b);
        }

        private void HandleNotificationsRead(ApiCtx ctx)
        {
            bool all = BodyBool(ctx, "all", false);
            long id = BodyLong(ctx, "id", 0);
            // a grouped row marks several at once; one id stays the common case
            List<object> raw = Json.Get(ctx.Body, "ids") as List<object>;
            if (raw != null && raw.Count > 0)
            {
                List<long> ids = new List<long>();
                for (int i = 0; i < raw.Count && ids.Count < 100; i++)
                {
                    long one = 0;
                    if (raw[i] is double) one = (long)(double)raw[i];
                    else if (raw[i] is long) one = (long)raw[i];
                    else if (raw[i] != null) long.TryParse(Convert.ToString(raw[i]), out one);
                    if (one > 0) ids.Add(one);
                }
                _store.MarkNotifications(ctx.User.Id, ids);
            }
            else
            {
                _store.MarkNotifications(ctx.User.Id, id, all);
            }
            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("unread", _store.UnreadNotifications(ctx.User.Id));
            SendOk(ctx, b);
        }

        // ========================================================= live notifications

        /// <summary>
        /// Long poll: blocks until a notification newer than `after` exists or the
        /// timeout expires, then answers with the new ones. Used by the SPA so new
        /// likes/comments/mentions pop up instantly instead of on the next poll tick.
        /// </summary>
        private void HandleNotificationsWait(ApiCtx ctx)
        {
            long after = LongQuery(ctx, "after");
            int timeout = _cfg.NotifyWaitSec;
            string raw = GetQuery(ctx.Query, "timeout");
            if (!string.IsNullOrEmpty(raw))
            {
                int parsed;
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) timeout = parsed;
            }
            if (timeout < 1) timeout = 1;
            if (timeout > 25) timeout = 25;
            if (!_cfg.LiveNotifications) timeout = 1;

            if (!EnterWait())
            {
                JsonBuilder bb = new JsonBuilder(256);
                bb.BeginObject();
                bb.Name("notifications").BeginArray().EndArray();
                AppendCounters(bb, ctx.User);
                bb.Prop("latest", _store.LatestNotificationId(ctx.User.Id));
                bb.Prop("live", _cfg.LiveNotifications);
                bb.Prop("busy", true);
                SendOk(ctx, bb);
                return;
            }

            List<Notification> fresh = new List<Notification>();
            try
            {
                DateTime until = DateTime.UtcNow.AddSeconds(timeout);
                while (true)
                {
                    if (_store.LatestNotificationId(ctx.User.Id) > after)
                    {
                        List<Notification> all = _store.NotificationsFor(ctx.User.Id, 0, 20);
                        for (int i = 0; i < all.Count; i++) if (all[i].Id > after) fresh.Add(all[i]);
                        if (fresh.Count > 0) break;
                    }
                    if (DateTime.UtcNow >= until) break;
                    // short sleeps keep shutdown responsive while staying cheap
                    Thread.Sleep(350);
                }
            }
            finally
            {
                ExitWait();
            }

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("notifications").BeginArray();
            for (int i = 0; i < fresh.Count; i++) b.Raw(NotificationView(fresh[i], ctx.User));
            b.EndArray();
            AppendCounters(b, ctx.User);
            b.Prop("latest", _store.LatestNotificationId(ctx.User.Id));
            b.Prop("live", _cfg.LiveNotifications);
            SendOk(ctx, b);
        }

        /// <summary>
        /// The three counters the shell shows. They ride along with every long-poll
        /// reply, so the badges move the moment something arrives instead of waiting
        /// for the next page load.
        /// </summary>
        private void AppendCounters(JsonBuilder b, User user)
        {
            b.Prop("unread", _store.UnreadNotifications(user.Id));
            b.Prop("unreadMessages", _store.UnreadMessages(user.Id));
            b.Prop("friendRequests", _store.PendingRequests(user.Id).Count);
        }

        // ============================================================= online

        private void HandleOnline(ApiCtx ctx)
        {
            List<User> users = _store.OnlineUsers(_cfg.OnlineWindowSec, 60);
            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("users").BeginArray();
            for (int i = 0; i < users.Count; i++) b.Raw(UserView(users[i], ctx.User, false));
            b.EndArray();
            b.Prop("online", _store.CountOnline(_cfg.OnlineWindowSec));
            b.Prop("total", _store.CountUsers());
            SendOk(ctx, b);
        }

        /// <summary>
        /// The public theming surface: what template is in force right now, what the
        /// instance offers, and the holiday calendar. Deliberately unauthenticated
        /// and plain JSON, so a launcher, a widget, a kiosk or a deployment script
        /// can ask "what does this instance look like today" without a session.
        ///
        ///   GET /api/theme
        ///   {"ok":true,"skin":"horror","configured":"branded","active":"horror",
        ///    "locked":false,"effects":true,"schedule":"...","skins":[{id,effect}]}
        /// </summary>
        private void HandleTheme(HttpRequest req, HttpResponse resp)
        {
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("skin", _cfg.EffectiveSkin());
            b.Prop("configured", _cfg.Skin);
            b.Prop("locked", _cfg.SkinLocked);
            b.Prop("effects", _cfg.EffectsEnabled);
            b.Prop("schedule", _cfg.SkinSchedule);
            // non-empty only while a holiday range is actually in force
            b.Prop("active", Config.ScheduledSkin(_cfg.SkinSchedule, DateTime.Now));
            b.Name("skins").BeginArray();
            for (int i = 0; i < Config.Skins.Length; i++)
            {
                b.BeginObject();
                b.Prop("id", Config.Skins[i]);
                b.Prop("effect", Config.DefaultEffect(Config.Skins[i]));
                b.EndObject();
            }
            b.EndArray();
            b.EndObject();
            _web.SendJson(req, resp, 200, b.ToString());
        }

        private void HandleStats(ApiCtx ctx)
        {
            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Prop("users", _store.CountUsers());
            b.Prop("online", _store.CountOnline(_cfg.OnlineWindowSec));
            b.Prop("posts", _store.CountAllPosts());
            b.Prop("comments", _store.CountAllComments());
            b.Prop("likes", _store.CountAllLikes());
            b.Prop("messages", _store.CountAllMessages());
            b.Prop("groups", _store.CountGroups());
            b.Prop("peakOnline", _stats.PeakOnline);
            b.Prop("visitsTotal", _stats.VisitsTotal);
            b.Prop("uniqueTotal", _stats.UniqueTotal);
            b.Prop("visitsToday", _stats.ViewsToday());
            b.Prop("uniqueToday", _stats.UniqueToday());
            b.Prop("starts", _stats.Starts);
            b.Name("days").BeginArray();
            List<KeyValuePair<string, DayStat>> days = _stats.RecentDays(7);
            for (int i = 0; i < days.Count; i++)
            {
                b.BeginObject();
                b.Prop("day", days[i].Key);
                b.Prop("views", days[i].Value.Views);
                b.Prop("unique", days[i].Value.Unique);
                b.EndObject();
            }
            b.EndArray();
            SendOk(ctx, b);
        }

        // ============================================================= groups

        private void HandleGroups(ApiCtx ctx)
        {
            if (IsMethod(ctx.Req, "GET"))
            {
                List<Group> groups = _store.GroupsFor(ctx.User.Id);
                JsonBuilder b = new JsonBuilder(4096);
                b.BeginObject();
                b.Name("groups").BeginArray();
                for (int i = 0; i < groups.Count; i++) b.Raw(GroupView(groups[i], ctx.User));
                b.EndArray();
                SendOk(ctx, b);
                return;
            }
            RequireMethod(ctx.Req.Method, "POST");
            HandleGroupCreate(ctx);
        }

        private void HandleGroupCreate(ApiCtx ctx)
        {
            if (!Allow(ctx.User.Id, "group", 5, 3600))
                throw new ApiException(429, "slow-down", "Too many groups");
            string name = Util.SingleLine(BodyStr(ctx, "name", ""), 80);
            if (name.Length < 2) throw new ApiException(400, "bad-name", "Group name is too short");
            string description = Util.CleanText(BodyStr(ctx, "description", ""), 2000);
            string visibility = BodyStr(ctx, "visibility", "public").Trim().ToLowerInvariant();
            Group g = _store.CreateGroup(ctx.User.Id, name, description, visibility);
            Log.Info("DATA", "group #" + g.Id + " " + g.Name + " created by @" + ctx.User.Username);

            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("group").Raw(GroupView(g, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleGroup(ApiCtx ctx)
        {
            RequireMethod(ctx.Req.Method, "GET");
            long id = LongQuery(ctx, "id");
            Group g = _store.FindGroup(id);
            if (g == null) throw new ApiException(404, "no-group", "Group not found");
            bool member = g.Members.Contains(ctx.User.Id) || g.Owner == ctx.User.Id;

            // A closed community is not a black box: outsiders get a teaser with
            // the name, the description and a "ask to join" button, but no posts.
            if (g.Visibility == "private" && !member)
            {
                JsonBuilder teaser = new JsonBuilder(1024);
                teaser.BeginObject();
                teaser.Name("group").Raw(GroupView(g, ctx.User));
                teaser.Prop("limited", true);
                teaser.Name("posts").BeginArray().EndArray();
                teaser.Name("members").BeginArray().EndArray();
                SendOk(ctx, teaser);
                return;
            }

            List<Post> posts = _store.GroupFeed(g.Id, ctx.User.Id, 0, 10);
            List<User> members = new List<User>();
            for (int i = 0; i < g.Members.Count && i < 60; i++)
            {
                User u = _store.FindUser(g.Members[i]);
                if (u != null) members.Add(u);
            }

            JsonBuilder b = new JsonBuilder(8192);
            b.BeginObject();
            b.Name("group").Raw(GroupView(g, ctx.User));
            AppendPosts(b, "posts", posts, ctx.User);
            b.Name("members").BeginArray();
            for (int i = 0; i < members.Count; i++) b.Raw(UserView(members[i], ctx.User, false));
            b.EndArray();
            // the editor list and the queue are for moderators only
            if (SocialStore.CanModerate(g, ctx.User))
            {
                b.Name("editors").BeginArray();
                for (int i = 0; i < g.Editors.Count; i++)
                {
                    User u = _store.FindUser(g.Editors[i]);
                    if (u != null) b.Raw(UserSummary(u));
                }
                b.EndArray();
            }
            b.Prop("limited", false);
            SendOk(ctx, b);
        }

        private void HandleGroupJoin(ApiCtx ctx, bool join)
        {
            long id = BodyLong(ctx, "id", 0);
            Group g = _store.FindGroup(id);
            if (g == null) throw new ApiException(404, "no-group", "Group not found");

            bool requested = false;
            if (join)
            {
                // a closed community needs an editor to let you in
                if (g.Visibility == "private" && g.Owner != ctx.User.Id && !g.Members.Contains(ctx.User.Id))
                {
                    _store.RequestJoin(g.Id, ctx.User.Id);
                    NotifyGroupModerators(g, ctx.User, "wants to join " + g.Name, "#/group/" + g.Id);
                    requested = true;
                    Log.Info("GROUP", "@" + ctx.User.Username + " asked to join " + g.Name);
                }
                else
                {
                    _store.JoinGroup(id, ctx.User.Id);
                }
            }
            else if (!_store.LeaveGroup(id, ctx.User.Id))
                throw new ApiException(400, "owner", "The owner cannot leave the community");

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("group").Raw(GroupView(g, ctx.User));
            b.Prop("requested", requested);
            SendOk(ctx, b);
        }

        private void HandleGroupEdit(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Group g = _store.FindGroup(id);
            if (g == null) throw new ApiException(404, "no-group", "Group not found");
            if (g.Owner != ctx.User.Id && !ctx.User.IsAdmin)
                throw new ApiException(403, "not-owner", "Only the owner can edit the group");

            string name = BodyStr(ctx, "name", g.Name).Trim();
            if (name.Length < 2) throw new ApiException(400, "bad-name", "Name is too short");
            if (name.Length > 80) name = Util.SingleLine(name, 80);

            _store.UpdateGroup(g.Id, name, BodyStr(ctx, "description", g.Description),
                BodyStr(ctx, "visibility", g.Visibility));
            if (ctx.Body.ContainsKey("postPolicy"))
                _store.SetGroupPolicy(g.Id, BodyStr(ctx, "postPolicy", g.PostPolicy));
            Log.Info("DATA", "group #" + g.Id + " edited by @" + ctx.User.Username);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("group").Raw(GroupView(g, ctx.User));
            SendOk(ctx, b);
        }

        private void HandleGroupAvatar(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            Group g = _store.FindGroup(id);
            if (g == null) throw new ApiException(404, "no-group", "Group not found");
            if (g.Owner != ctx.User.Id && !ctx.User.IsAdmin)
                throw new ApiException(403, "not-owner", "Only the owner can edit the group");

            string err;
            string url = _media.SaveDataUrl(BodyStr(ctx, "data", ""), "group", _cfg.MaxAvatarKB, out err);
            if (url == null) throw new ApiException(400, err, "Image could not be saved");
            string old = g.Avatar;
            _store.SetGroupAvatar(g.Id, url);
            if (!string.IsNullOrEmpty(old)) _media.Delete(old);

            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("avatar", url);
            SendOk(ctx, b);
        }

        private void HandleGroupKick(ApiCtx ctx)
        {
            long id = BodyLong(ctx, "id", 0);
            long userId = BodyLong(ctx, "user", 0);
            Group g = _store.FindGroup(id);
            if (g == null) throw new ApiException(404, "no-group", "Group not found");
            RequireModerator(g, ctx.User);
            if (userId == g.Owner) throw new ApiException(400, "owner", "The owner cannot be removed");
            // an editor can remove members, but not another editor
            if (g.Editors.Contains(userId) && g.Owner != ctx.User.Id && !ctx.User.IsAdmin)
                throw new ApiException(403, "owner-only", "Only the owner can remove an editor");
            if (!_store.RemoveGroupMember(g.Id, userId))
                throw new ApiException(400, "not-member", "That user is not a member");

            _store.Notify(userId, ctx.User.Id, "group", "removed you from " + g.Name, "#/group/" + g.Id);
            Log.Info("DATA", "@" + ctx.User.Username + " removed #" + userId + " from group #" + g.Id);

            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Name("group").Raw(GroupView(g, ctx.User));
            SendOk(ctx, b);
        }

        // ============================================================== tags

        private void HandleTag(ApiCtx ctx)
        {
            string tag = (GetQuery(ctx.Query, "tag") ?? "").Trim();
            if (tag.StartsWith("#", StringComparison.Ordinal)) tag = tag.Substring(1);
            tag = tag.ToLowerInvariant();
            if (tag.Length < 2 || tag.Length > 40)
                throw new ApiException(400, "bad-tag", "Tag must be 2-40 characters");

            int limit = LimitParam(ctx, 20, 50);
            long before = LongQuery(ctx, "before");
            List<Post> posts = _store.PostsByTag(tag, ctx.User.Id, before, limit + 1);
            bool hasMore = posts.Count > limit;
            if (hasMore) posts.RemoveAt(posts.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Prop("tag", tag);
            AppendPosts(b, "posts", posts, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", posts.Count == 0 ? 0 : posts[posts.Count - 1].Id);
            SendOk(ctx, b);
        }

        private void HandleTags(ApiCtx ctx)
        {
            List<KeyValuePair<string, int>> tags = _store.TopTags(20);
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("tags").BeginArray();
            for (int i = 0; i < tags.Count; i++)
            {
                b.BeginObject();
                b.Prop("tag", tags[i].Key);
                b.Prop("count", tags[i].Value);
                b.EndObject();
            }
            b.EndArray();
            SendOk(ctx, b);
        }

        private void HandleGroupFeed(ApiCtx ctx)
        {
            long id = LongQuery(ctx, "id");
            Group g = _store.FindGroup(id);
            if (g == null) throw new ApiException(404, "no-group", "Group not found");
            bool member = g.Members.Contains(ctx.User.Id) || g.Owner == ctx.User.Id;
            if (g.Visibility == "private" && !member) throw new ApiException(403, "private", "This group is private");
            int limit = LimitParam(ctx, 20, 50);
            long before = LongQuery(ctx, "before");
            List<Post> posts = _store.GroupFeed(id, ctx.User.Id, before, limit + 1);
            bool hasMore = posts.Count > limit;
            if (hasMore) posts.RemoveAt(posts.Count - 1);

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();
            b.Name("group").Raw(GroupView(g, ctx.User));
            AppendPosts(b, "posts", posts, ctx.User);
            b.Prop("hasMore", hasMore);
            b.Prop("next", posts.Count == 0 ? 0 : posts[posts.Count - 1].Id);
            SendOk(ctx, b);
        }

        // ============================================================= report

        private void HandleReport(ApiCtx ctx)
        {
            if (!Allow(ctx.User.Id, "report", _cfg.ReportsPerHour, 3600))
                throw new ApiException(429, "slow-down", "Too many reports");
            string type = BodyStr(ctx, "type", "").Trim().ToLowerInvariant();
            if (type != "post" && type != "comment" && type != "user" && type != "message" &&
                type != "sticker")
                throw new ApiException(400, "bad-type", "Unknown report type");
            long target = BodyLong(ctx, "target", 0);
            if (target <= 0) throw new ApiException(400, "bad-target", "Missing target");
            string reason = Util.CleanText(BodyStr(ctx, "reason", ""), 1000);
            if (reason.Length == 0) throw new ApiException(400, "empty", "Describe the problem");

            // a sticker pack can only be reported by somebody who can see it, or
            // the report queue becomes a way to probe for private packs by id
            if (type == "sticker")
            {
                StickerPackRec pack = _store.FindStickerPack(target);
                bool visible = pack != null && (pack.Shared || pack.Owner == ctx.User.Id ||
                                                Perms.Has(ctx.User, Perms.Stickers));
                if (!visible) throw new ApiException(404, "no-pack", "That pack is not there");
            }

            Report r = _store.CreateReport(type, target, ctx.User.Id, reason);
            _stats.OnReport();
            List<User> users = _store.AllUsers();
            for (int i = 0; i < users.Count; i++)
            {
                User staff = users[i];
                if (staff.Deleted) continue;
                bool tell = staff.Role == "admin" ||
                            (type == "sticker" && Perms.Has(staff, Perms.Stickers));
                if (!tell) continue;
                _store.Notify(staff.Id, ctx.User.Id, "report", "new report #" + r.Id + " (" + type + ")", "#/admin/reports");
            }

            JsonBuilder b = new JsonBuilder(128);
            b.BeginObject();
            b.Prop("id", r.Id);
            SendOk(ctx, b);
        }

        // ============================================================ helpers

        private bool CanViewPost(User viewer, Post p)
        {
            if (p == null || p.Deleted) return false;
            if (p.Group > 0)
            {
                Group g = _store.FindGroup(p.Group);
                if (g == null) return false;
                if (g.Visibility == "private" && (viewer == null || (!g.Members.Contains(viewer.Id) && g.Owner != viewer.Id)))
                    return false;
                return _store.VisibleTo(viewer == null ? 0 : viewer.Id, p);
            }
            return _store.VisibleTo(viewer == null ? 0 : viewer.Id, p);
        }

        private bool CanPostOnWall(User viewer, User wall)
        {
            if (viewer == null || wall == null || wall.Deleted || wall.Banned) return false;
            if (viewer.Id == wall.Id) return true;
            bool friend = _store.AreFriends(viewer.Id, wall.Id);
            if (!Privacy.Allows(wall, viewer, "wall", friend)) return false;
            // posting on a wall has always required friendship, and the default
            // "all" must not quietly turn walls into open boards
            return friend;
        }

        private void AppendPosts(JsonBuilder b, string name, List<Post> posts, User viewer)
        {
            b.Name(name).BeginArray();
            for (int i = 0; i < posts.Count; i++) b.Raw(PostView(posts[i], viewer));
            b.EndArray();
        }
    }
}

