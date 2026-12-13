using System;
using System.Collections.Generic;
using Social.Core;

namespace Social.Web
{
    public sealed partial class ApiRouter
    {
        // ============================================================== views

        private string UserSummary(User u)
        {
            if (u == null) return "null";
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("id", u.Id);
            b.Prop("username", u.Username);
            b.Prop("displayName", u.DisplayName);
            b.Prop("avatar", u.Avatar);
            b.Prop("role", u.Role);
            b.Prop("status", Util.SingleLine(u.Status, _cfg.MaxStatusLength));
            b.Prop("online", !u.HideOnline && (DateTime.UtcNow - u.LastSeen).TotalSeconds <= _cfg.OnlineWindowSec);
            if (u.Vip) b.Prop("vip", true);
            b.EndObject();
            return b.ToString();
        }

        private string UserView(User u, User viewer, bool full)
        {
            if (u == null) return "null";
            bool self = viewer != null && viewer.Id == u.Id;
            bool staff = viewer != null && StaffSeesAll(viewer);
            bool friend = viewer != null && !self && _store.AreFriends(viewer.Id, u.Id);
            FriendLink link = viewer != null && !self ? _store.Friendship(viewer.Id, u.Id) : null;
            bool online = !u.HideOnline && (DateTime.UtcNow - u.LastSeen).TotalSeconds <= _cfg.OnlineWindowSec;

            JsonBuilder b = new JsonBuilder(full ? 1024 : 512);
            b.BeginObject();
            b.Prop("id", u.Id);
            b.Prop("username", u.Username);
            b.Prop("displayName", u.DisplayName);
            b.Prop("avatar", u.Avatar);
            b.Prop("role", u.Role);
            b.Prop("status", Util.SingleLine(u.Status, _cfg.MaxStatusLength));
            b.Prop("online", self || online);
            b.Prop("isFriend", friend);
            b.Prop("isSelf", self);
            b.Prop("requestPending", viewer != null && link != null && link.Status == "pending" && link.From == viewer.Id);
            b.Prop("incomingRequest", viewer != null && link != null && link.Status == "pending" && link.To == viewer.Id);
            b.Prop("blocked", link != null && link.Status == "blocked");
            b.Prop("privacy", u.Privacy);
            b.Prop("friends", _store.CountFriends(u.Id));
            int postCount = _store.CountPosts(u.Id);
            b.Prop("posts", postCount);
            b.Prop("canMessage", CanMessageUser(viewer, u));
            b.Prop("canCall", !self && viewer != null && _cfg.MaxCallMembers >= 2 && CanCallUser(viewer, u));
            b.Prop("mood", u.Mood);
            b.Prop("legacySource", u.LegacySource);
            if (!string.IsNullOrEmpty(u.Badges)) b.Prop("badges", u.Badges);
            if (self || staff) b.Prop("canGames", u.CanGames || u.IsAdmin || Perms.Has(u, Perms.Games));
            b.Prop("vip", u.Vip);
            b.Prop("cover", u.Cover);
            if (self || staff)
            {
                b.Name("privacyPrefs").BeginObject();
                Dictionary<string, string> prefs = Privacy.Parse(u.PrivacyPrefs);
                for (int i = 0; i < Privacy.Scopes.Length; i++)
                    b.Prop(Privacy.Scopes[i], prefs[Privacy.Scopes[i]]);
                b.EndObject();
            }
            if (self || staff)
            {
                List<string> perms = Perms.Effective(u);
                b.Name("perms").BeginArray();
                for (int i = 0; i < perms.Count; i++) b.Str(perms[i]);
                b.EndArray();
            }
            if (self || staff) b.Prop("lastSeen", Util.Iso(u.LastSeen));
            else if (!u.HideOnline) b.Prop("lastSeen", Util.Iso(u.LastSeen));
            else b.Prop("lastSeen", "");

            if (full)
            {
                bool showPrivate = self || staff || friend || u.Privacy == "public";
                b.Prop("bio", showPrivate ? u.Bio : "");
                b.Prop("city", showPrivate ? u.City : "");
                b.Prop("country", showPrivate ? u.Country : "");
                b.Prop("birthday", showPrivate ? u.Birthday : "");
                b.Prop("gender", showPrivate ? u.Gender : "");
                b.Prop("website", showPrivate ? u.Website : "");
                b.Prop("favGames", showPrivate ? u.FavGames : "");
                b.Prop("favMovies", showPrivate ? u.FavMovies : "");
                b.Prop("favMusic", showPrivate ? u.FavMusic : "");
                b.Prop("favBooks", showPrivate ? u.FavBooks : "");
                b.Prop("persona", showPrivate ? u.Persona : "");
                b.Prop("created", Util.Iso(u.Created));
                // The old-VK joke: how filled-in the profile is, plus a separate
                // achievement counter. Derived, never stored, so it cannot drift.
                List<ProfileScore.Item> score = ProfileScore.Checklist(u, postCount);
                b.Name("rating").BeginObject()
                    .Prop("percent", ProfileScore.Percent(score))
                    .Prop("badges", ProfileScore.BadgeCount(u.Badges));
                // what to fill in next is only the owner's business
                if (self || staff)
                {
                    List<string> missing = ProfileScore.Missing(score);
                    b.Name("missing").BeginArray();
                    for (int i = 0; i < missing.Count; i++) b.Str(missing[i]);
                    b.EndArray();
                }
                b.EndObject();
                b.Prop("karma", u.Karma);
                b.Prop("likes", _store.CountLikesGiven(u.Id));
                b.Prop("theme", u.Theme);
                if (!string.IsNullOrEmpty(u.Skin)) b.Prop("skin", u.Skin);
                if (!string.IsNullOrEmpty(u.Effect)) b.Prop("effect", u.Effect);
                if (!string.IsNullOrEmpty(u.Font)) b.Prop("font", u.Font);
                if (!string.IsNullOrEmpty(u.Pack)) b.Prop("pack", u.Pack);
                b.Prop("lang", u.Lang);
                b.Prop("sound", u.Sound);
                b.Prop("hideOnline", u.HideOnline);
                if (self || staff)
                {
                    b.Prop("email", u.Email);
                    b.Prop("notifyMute", u.NotifyMute);
                    b.Prop("banned", u.Banned);
                    b.Prop("banReason", u.BanReason);
                    b.Prop("bannedUntil", u.BannedUntil == DateTime.MinValue ? "" : Util.Iso(u.BannedUntil));
                    b.Prop("warnings", u.Warnings);
                }
            }
            b.EndObject();
            return b.ToString();
        }

        private string MeView(User u, Session s)
        {
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Name("user").Raw(UserView(u, u, true));
            b.Prop("unreadNotifications", _store.UnreadNotifications(u.Id));
            b.Prop("unreadMessages", _store.UnreadMessages(u.Id));
            b.Prop("friendRequests", _store.PendingRequests(u.Id).Count);
            b.Prop("sessions", _sessions.CountForUser(u.Id));
            b.Prop("isAdmin", u.Role == "admin");
            b.Prop("isModerator", u.IsModerator);
            // the granular set, so the SPA can hide the tabs a janitor cannot open
            List<string> perms = Perms.Effective(u);
            b.Name("perms").BeginArray();
            for (int i = 0; i < perms.Count; i++) b.Str(perms[i]);
            b.EndArray();
            b.Prop("storageReadOnly", _store.IsReadOnly);
            b.Prop("lastSave", _store.LastSaveUtc == DateTime.MinValue ? "" : Util.Iso(_store.LastSaveUtc));
            b.Prop("online", _store.CountOnline(_cfg.OnlineWindowSec));
            b.Prop("sessionCreated", Util.Iso(s == null ? DateTime.UtcNow : s.Created));
            b.Prop("mutedUntil", u.MutedUntil == DateTime.MinValue ? "" : Util.Iso(u.MutedUntil));
            b.Prop("muteReason", u.MuteReason);
            b.EndObject();
            return b.ToString();
        }

        private string PostView(Post p, User viewer)
        {
            if (p == null) return "null";
            User author = _store.FindUser(p.Author);
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Prop("id", p.Id);
            b.Name("author").Raw(UserSummary(author));
            b.Prop("wall", p.Wall);
            b.Prop("group", p.Group);
            b.Prop("body", p.Body);
            b.Prop("image", p.Image);
            b.Prop("video", p.Video);
            b.Prop("created", Util.Iso(p.Created));
            b.Prop("edited", p.Edited == DateTime.MinValue ? "" : Util.Iso(p.Edited));
            // a row written before the counter existed still knows it was edited, so
            // it reports one revision rather than zero
            b.Prop("edits", p.EditCount > 0 ? p.EditCount
                : (p.Edited == DateTime.MinValue ? 0 : 1));
            b.Prop("visibility", p.Visibility);
            b.Prop("likes", p.Likes.Count);
            b.Prop("liked", viewer != null && p.Likes.Contains(viewer.Id));
            b.Prop("comments", p.Comments);
            b.Prop("canDelete", CanDeletePost(viewer, p));
            b.Prop("canEdit", CanEditPost(viewer, p));
            b.Prop("canPin", CanPinPost(viewer, p));
            b.Prop("canComment", viewer != null && _store.VisibleTo(viewer.Id, p));
            // "edited 2×" is public; the old text is not. The client needs to know
            // which one it is looking at, so the mark is only a button when the
            // server would actually answer.
            b.Prop("canSeeEdits", viewer != null && (p.Author == viewer.Id || Perms.SeesAll(viewer)));
            b.Prop("pinned", p.Pinned);
            b.Prop("pending", p.Pending);
            b.Prop("reposts", p.Reposts);
            if (p.RepostOf > 0)
            {
                Post origin = _store.FindPost(p.RepostOf);
                if (origin != null && !origin.Deleted)
                {
                    User originAuthor = _store.FindUser(origin.Author);
                    b.Name("repostOf").BeginObject()
                        .Prop("id", origin.Id)
                        .Prop("body", Util.SingleLine(origin.Body, 600))
                        .Prop("image", origin.Image)
                        .Prop("video", origin.Video)
                        .Prop("created", Util.Iso(origin.Created))
                        .Prop("deleted", false)
                        .Prop("likes", origin.Likes.Count)
                        .Prop("comments", origin.Comments)
                        .Prop("reposts", origin.Reposts)
                        .EndObject();
                    // the embedded card needs the original author's name and avatar
                    b.Name("repostAuthor").Raw(UserSummary(originAuthor));
                }
                else
                {
                    b.Name("repostOf").BeginObject()
                        .Prop("id", p.RepostOf)
                        .Prop("deleted", true)
                        .EndObject();
                }
            }
            b.Prop("scheduledFor", p.ScheduledFor == DateTime.MinValue ? "" : Util.Iso(p.ScheduledFor));
            b.Prop("bookmarked", viewer != null && _store.IsBookmarked(viewer.Id, p.Id));
            b.Prop("legacySource", p.LegacySource);
            List<KeyValuePair<string, List<long>>> postReactions = Reactions.Parse(p.Reactions);
            if (postReactions.Count > 0)
            {
                b.Name("reactions").BeginArray();
                for (int i = 0; i < postReactions.Count; i++)
                {
                    b.BeginObject()
                        .Prop("emoji", postReactions[i].Key)
                        .Prop("count", postReactions[i].Value.Count)
                        .Prop("mine", viewer != null && postReactions[i].Value.Contains(viewer.Id))
                        .EndObject();
                }
                b.EndArray();
            }
            if (Polls.Has(p))
            {
                List<string> options = Polls.Options(p);
                List<List<long>> votes = Polls.Votes(p);
                int mine = viewer == null ? -1 : Polls.IndexOfVote(p, viewer.Id);
                int total = Polls.Total(p);
                b.Name("poll").BeginObject()
                    .Prop("question", p.PollQuestion)
                    .Prop("total", total)
                    .Prop("myVote", mine);
                b.Name("options").BeginArray();
                for (int i = 0; i < options.Count; i++)
                {
                    int count = i < votes.Count ? votes[i].Count : 0;
                    int percent = total == 0 ? 0 : (int)Math.Round(count * 100.0 / total);
                    b.BeginObject()
                        .Prop("text", options[i])
                        .Prop("votes", count)
                        .Prop("percent", percent)
                        .Prop("mine", i == mine)
                        .EndObject();
                }
                b.EndArray();
                b.EndObject();
            }
            if (p.Wall > 0)
            {
                User wallUser = _store.FindUser(p.Wall);
                if (wallUser != null) b.Name("wallUser").Raw(UserSummary(wallUser));
            }
            b.EndObject();
            return b.ToString();
        }

        private string CommentView(Comment c, User viewer)
        {
            if (c == null) return "null";
            User author = _store.FindUser(c.Author);
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("id", c.Id);
            b.Prop("post", c.Post);
            b.Name("author").Raw(UserSummary(author));
            b.Prop("body", c.Body);
            b.Prop("created", Util.Iso(c.Created));
            b.Prop("canDelete", CanDeleteComment(viewer, c));
            b.EndObject();
            return b.ToString();
        }

        private string MessageView(Message m, User viewer)
        {
            if (m == null) return "null";
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("id", m.Id);
            b.Prop("from", m.From);
            b.Prop("to", m.To);
            b.Prop("body", m.Body);
            b.Prop("image", m.Image);
            b.Prop("video", m.Video);
            if (!string.IsNullOrEmpty(m.Images))
            {
                b.Name("images").BeginArray();
                string[] parts = m.Images.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                    if (parts[i].Trim().Length > 0) b.Str(parts[i].Trim());
                b.EndArray();
            }
            b.Prop("audio", m.Audio);
            b.Prop("audioSec", m.AudioSec);
            if (!string.IsNullOrEmpty(m.FileUrl))
            {
                b.Prop("file", m.FileUrl);
                b.Prop("fileName", m.FileName);
                b.Prop("fileSize", m.FileSize);
            }
            if (!string.IsNullOrEmpty(m.Sticker))
            {
                // the id and the url, so a client never has to know the folder layout.
                // The url goes through the store because an uploaded sticker lives in
                // a pack that may have been deleted or made private since.
                b.Prop("sticker", m.Sticker);
                b.Prop("stickerUrl", _store.StickerUrl(m.Sticker, viewer == null ? 0 : viewer.Id));
            }
            b.Prop("created", Util.Iso(m.Created));
            b.Prop("read", m.Read);
            b.Prop("mine", viewer != null && m.From == viewer.Id);
            // a revoked message is a tombstone: no text, no files, but the row stays
            b.Prop("revoked", m.Revoked);
            if (m.Revoked) b.Prop("revokedAt", Util.Iso(m.RevokedAt));
            if (m.Pinned) b.Prop("pinned", true);
            // "delete for everyone" is only offered while the window is open
            if (viewer != null && m.From == viewer.Id && !m.Revoked && _cfg.MessageRevokeMin > 0 &&
                (DateTime.UtcNow - m.Created).TotalMinutes <= _cfg.MessageRevokeMin)
                b.Prop("canRevoke", true);
            if (m.ForwardedFrom > 0)
            {
                User author = _store.FindUser(m.ForwardedFrom);
                b.Name("forwardedFrom").BeginObject()
                    .Prop("id", m.ForwardedFrom)
                    .Prop("username", author == null ? "" : author.Username)
                    .Prop("displayName", author == null ? "" : author.DisplayName)
                    .EndObject();
            }
            List<KeyValuePair<string, List<long>>> reactions = Reactions.Parse(m.Reactions);
            if (reactions.Count > 0)
            {
                b.Name("reactions").BeginArray();
                for (int i = 0; i < reactions.Count; i++)
                {
                    b.BeginObject()
                        .Prop("emoji", reactions[i].Key)
                        .Prop("count", reactions[i].Value.Count)
                        .Prop("mine", viewer != null && reactions[i].Value.Contains(viewer.Id))
                        .EndObject();
                }
                b.EndArray();
            }
            if (m.ReplyTo > 0)
            {
                Message q = _store.FindMessage(m.ReplyTo);
                if (q != null)
                {
                    b.Name("replyTo").BeginObject()
                        .Prop("id", q.Id)
                        .Prop("from", q.From)
                        // a quoted message that was taken back says so, instead of
                        // quoting the text its author just deleted
                        .Prop("body", q.Revoked ? "" : Util.SingleLine(q.Body, 120))
                        .Prop("image", q.Revoked ? "" : q.Image)
                        .Prop("revoked", q.Revoked)
                        .Prop("mine", viewer != null && q.From == viewer.Id)
                        .EndObject();
                }
            }
            b.EndObject();
            return b.ToString();
        }

        /// <summary>
        /// One waiting message, as the composer sees it: the id to cancel it by, the
        /// text, when it goes out, and who it is for - the sender's own list shows
        /// "to Nina, 21:00", the per-conversation strip ignores the recipient.
        /// </summary>
        private string ScheduledView(ScheduledMessage s)
        {
            JsonBuilder b = new JsonBuilder(384);
            b.BeginObject();
            b.Prop("id", s.Id);
            b.Name("to").Raw(UserSummary(_store.FindUser(s.To)));
            b.Prop("body", s.Body);
            b.Prop("replyTo", s.ReplyTo);
            b.Prop("created", Util.Iso(s.Created));
            b.Prop("sendAt", Util.Iso(s.SendAt));
            b.EndObject();
            return b.ToString();
        }

        private string NotificationView(Notification n, User viewer)
        {
            if (n == null) return "null";
            User actor = _store.FindUser(n.Actor);
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("id", n.Id);
            b.Prop("type", n.Type);
            b.Name("actor").Raw(UserSummary(actor));
            b.Prop("text", n.Text);
            b.Prop("link", n.Link);
            b.Prop("created", Util.Iso(n.Created));
            b.Prop("read", n.Read);
            b.EndObject();
            return b.ToString();
        }

        private string GroupView(Group g, User viewer)
        {
            if (g == null) return "null";
            bool member = viewer != null && (g.Members.Contains(viewer.Id) || g.Owner == viewer.Id);
            string role = SocialStore.RoleIn(g, viewer == null ? 0 : viewer.Id);
            bool moderate = SocialStore.CanModerate(g, viewer);
            JsonBuilder b = new JsonBuilder(768);
            b.BeginObject();
            b.Prop("id", g.Id);
            b.Prop("name", g.Name);
            b.Prop("slug", g.Slug);
            b.Prop("description", g.Description);
            b.Prop("avatar", g.Avatar);
            b.Name("owner").Raw(UserSummary(_store.FindUser(g.Owner)));
            b.Prop("members", g.Members.Count);
            b.Prop("isMember", member);
            b.Prop("isOwner", viewer != null && g.Owner == viewer.Id);
            b.Prop("canManage", viewer != null && (g.Owner == viewer.Id || viewer.IsAdmin));
            b.Prop("visibility", g.Visibility);
            b.Prop("created", Util.Iso(g.Created));

            // communities
            b.Prop("role", role);
            b.Prop("canModerate", moderate);
            b.Prop("postPolicy", g.PostPolicy);
            b.Prop("editors", g.Editors.Count);
            b.Prop("requested", viewer != null && g.Requests.Contains(viewer.Id));
            b.Prop("requests", moderate ? g.Requests.Count : 0);
            b.Prop("pending", moderate ? _store.CountPending(g.Id) : 0);
            b.Prop("canPost", member && !g.Deleted &&
                              (g.PostPolicy != "editors" || moderate));
            b.EndObject();
            return b.ToString();
        }

        private string ThreadView(ThreadInfo t, User viewer)
        {
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("other").Raw(UserSummary(t.Other));
            b.Name("last").Raw(MessageView(t.Last, viewer));
            b.Prop("unread", t.Unread);
            b.Prop("typing", viewer != null && TypingRegistry.IsTyping(t.Other == null ? 0 : t.Other.Id, viewer.Id));
            b.EndObject();
            return b.ToString();
        }

        // ========================================================= permissions

        private bool CanViewProfile(User viewer, User target)
        {
            if (target == null || target.Deleted) return false;
            if (viewer != null && (viewer.Id == target.Id || StaffSeesAll(viewer))) return true;
            if (target.Privacy == "public" || string.IsNullOrEmpty(target.Privacy)) return true;
            if (viewer != null && _store.AreFriends(viewer.Id, target.Id)) return true;
            return false;
        }

        /// <summary>
        /// True when the account may look at anything. Delegates to
        /// <see cref="Perms.SeesAll"/>, which knows the granular rights.
        /// </summary>
        private static bool StaffSeesAll(User u)
        {
            return Perms.SeesAll(u);
        }

        private bool CanDeletePost(User viewer, Post p)
        {
            if (viewer == null || p == null) return false;
            if (Perms.Has(viewer, Perms.Posts)) return true;
            if (viewer.Id == p.Author) return true;
            if (p.Wall > 0 && viewer.Id == p.Wall) return true;
            return false;
        }

        private bool CanEditPost(User viewer, Post p)
        {
            if (viewer == null || p == null || p.Deleted) return false;
            return Perms.Has(viewer, Perms.Posts) || viewer.Id == p.Author;
        }

        private bool CanPinPost(User viewer, Post p)
        {
            if (viewer == null || p == null || p.Deleted) return false;
            if (Perms.Has(viewer, Perms.Posts) || viewer.Id == p.Author) return true;
            if (p.Wall > 0 && viewer.Id == p.Wall) return true;
            if (p.Group > 0)
            {
                Group g = _store.FindGroup(p.Group);
                if (g != null && g.Owner == viewer.Id) return true;
            }
            return false;
        }

        private bool CanDeleteComment(User viewer, Comment c)
        {
            if (viewer == null || c == null) return false;
            if (Perms.Has(viewer, Perms.Posts)) return true;
            if (viewer.Id == c.Author) return true;
            Post p = _store.FindPost(c.Post);
            if (p == null) return false;
            if (viewer.Id == p.Author) return true;
            if (p.Wall > 0 && viewer.Id == p.Wall) return true;
            return false;
        }

        private bool CanMessageUser(User viewer, User target)
        {
            if (viewer == null || target == null || target.Deleted || target.Banned) return false;
            // id 0 is the throwaway guest viewer: it may look, never talk
            if (viewer.Id <= 0 || viewer.Id == target.Id) return false;
            if (_store.IsBlocked(target.Id, viewer.Id) || _store.IsBlocked(viewer.Id, target.Id)) return false;
            if (target.Privacy == "public" || string.IsNullOrEmpty(target.Privacy))
                return Privacy.Allows(target, viewer, "write", _store.AreFriends(viewer.Id, target.Id));
            return _store.AreFriends(viewer.Id, target.Id);
        }

        /// <summary>True when the viewer may ring this person, by their own settings.</summary>
        private bool CanCallUser(User viewer, User target)
        {
            if (viewer == null || target == null) return false;
            if (!CanMessageUser(viewer, target)) return false;
            return Privacy.Allows(target, viewer, "call", _store.AreFriends(viewer.Id, target.Id));
        }

        private User RequireUser(long id)
        {
            User u = _store.FindUser(id);
            if (u == null || u.Deleted) throw new ApiException(404, "no-user", "User not found");
            return u;
        }

        private Post RequirePost(long id)
        {
            Post p = _store.FindPost(id);
            if (p == null || p.Deleted) throw new ApiException(404, "no-post", "Post not found");
            return p;
        }

        private string EmptyListJson(string name)
        {
            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            b.Name(name).BeginArray().EndArray();
            b.EndObject();
            return b.ToString();
        }
    }
}
