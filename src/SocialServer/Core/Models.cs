using System;
using System.Collections.Generic;

namespace Social.Core
{
    public sealed class User
    {
        public long Id;
        public string Username = "";
        public string DisplayName = "";
        public string Verifier = "";
        public string Salt = "";
        public string Recovery = "";
        public string RecoverySalt = "";
        public string Role = "user";
        public DateTime Created = DateTime.UtcNow;
        public DateTime LastSeen = DateTime.UtcNow;
        public DateTime LastLogin = DateTime.UtcNow;
        public string Status = "";
        public string Bio = "";
        public string City = "";
        public string Country = "";
        public string Birthday = "";
        public string Gender = "";
        public string Website = "";
        public string Avatar = "";
        public string Theme = "";
        // template chosen by this account; empty means "whatever the site default is"
        public string Skin = "";
        // atmosphere layer chosen by this account; empty means "the skin's default",
        // "none" means the user turned effects off
        public string Effect = "";
        // typography and sound sets; empty means "follow the site default"
        public string Font = "";
        public string Pack = "";
        public string Lang = "";
        public bool Sound = true;
        public string Privacy = "public";
        public bool HideOnline;
        public bool Banned;
        public string BanReason = "";
        public DateTime BannedUntil = DateTime.MinValue;
        public int Warnings;
        public int Karma;
        public string Email = "";
        public string IpHash = "";
        public int LoginCount;
        public bool Deleted;
        public DateTime LastPostAt = DateTime.MinValue;
        public DateTime LastCommentAt = DateTime.MinValue;
        public DateTime LastMessageAt = DateTime.MinValue;

        // profile extras (DeadVK had games/movies/music/books, a persona and a mood)
        public string FavGames = "";
        public string FavMovies = "";
        public string FavMusic = "";
        public string FavBooks = "";
        public string Persona = "";
        public string Mood = "";            // happy | sad | "" (legacy mood files)
        public string Badges = "";          // comma separated badge ids
        public string NotifyMute = "";      // comma separated notification types the user muted
        public string LegacySource = "";    // e.g. "deadvk" for imported accounts
        public string LegacyId = "";        // id in the old database

        // per-account privilege: may upload Flash games (admins always may)
        public bool CanGames;

        // cosmetic, like the old VK joke: a golden label and nothing else
        public bool Vip;

        // profile cover strip; empty = the default gradient
        public string Cover = "";

        // per-area privacy switches, see Core/Privacy.cs (empty = everything open)
        public string PrivacyPrefs = "";

        // granular moderator rights, see Core/Perms.cs (empty = every right)
        public string Perms = "";

        // chat mute: messages are refused until this moment (MinValue = not muted)
        public DateTime MutedUntil = DateTime.MinValue;
        public string MuteReason = "";

        public bool IsAdmin { get { return Role == "admin"; } }
        public bool IsModerator { get { return Role == "admin" || Role == "moderator"; } }
        public bool IsBannedNow { get { return Banned && (BannedUntil == DateTime.MinValue || BannedUntil > DateTime.UtcNow); } }
    }

    public sealed class Post
    {
        public long Id;
        public long Author;
        public long Wall;          // 0 = author's own wall, otherwise the profile owner
        public long Group;         // 0 = normal post
        public string Body = "";
        public string Image = "";
        public string Video = "";  // external video link (DeadVK had a video column)
        public DateTime Created = DateTime.UtcNow;
        public DateTime Edited = DateTime.MinValue;
        public string Visibility = "public";
        public List<long> Likes = new List<long>();
        public int Comments;
        public bool Deleted;
        public bool Pinned;
        public string LegacySource = "";
        public string LegacyId = "";

        // community moderation: a post waiting for an editor to approve it
        public bool Pending;

        // poll attached to the post (see Core/Polls.cs)
        public string PollQuestion = "";
        public string PollOptions = "";   // one option per line
        public string PollVotes = "";     // one line per option, voter ids comma separated

        // emoji reactions (see Core/Reactions.cs)
        public string Reactions = "";

        // future publication time; MinValue = published right away
        public DateTime ScheduledFor = DateTime.MinValue;

        // repost: id of the original post (0 = original) and how many times this
        // post has been shared further
        public long RepostOf;
        public int Reposts;

        // photo album this picture belongs to (0 = none)
        public long Album;

        // how many times the post has been edited. Kept as a counter rather than
        // counted from the history table, because history is trimmed: "edited 40
        // times" must not become "edited 20 times" once the oldest revision falls
        // off. 0 on a row written before this existed, which reads as 1 if Edited set.
        public int EditCount;
    }

    /// <summary>
    /// One saved revision of a post: what the post looked like *before* the edit
    /// that followed it. Storing the previous state (rather than the new one) means
    /// the live post is always the current version and nothing has to be rewritten
    /// on every change.
    /// </summary>
    public sealed class PostEdit
    {
        public long Id;
        public long Post;
        public long Editor;
        public string Body = "";
        public string Image = "";
        public string Video = "";
        public string Visibility = "public";
        public DateTime Created = DateTime.UtcNow;
    }

    public sealed class Bookmark
    {
        public long User;
        public long Post;
        public DateTime Created = DateTime.UtcNow;
    }

    /// <summary>
    /// An uploaded track or clip in a user's media library. The file lives under
    /// /media/library/ and the metadata here; nothing else references it.
    /// </summary>
    public sealed class MediaItem
    {
        public long Id;
        public long Owner;
        public string Kind = "audio";   // audio | video | game
        public string Title = "";
        public string Artist = "";
        public string Url = "";
        public long Size;
        public int Duration;            // seconds, 0 when the browser could not tell
        public long SavedFrom;          // owner id of the original when copied from a shelf
        public DateTime Created = DateTime.UtcNow;

        // games only
        public string Description = "";
        public int Plays;
        public List<long> Likes = new List<long>();
        public string Cover = "";       // preview image, empty = the gamepad placeholder
    }

    /// <summary>
    /// A named list of library items. Items are media ids in play order; a playlist
    /// never owns the files, so deleting a track simply leaves a gap.
    /// </summary>
    /// <summary>
    /// A named photo album. Albums never own the files: they are buckets of photo
    /// posts, so moving a photo between albums is one field on the post and
    /// deleting an album only drops the grouping.
    /// </summary>
    public sealed class Album
    {
        public long Id;
        public long Owner;
        public string Name = "";
        public string Description = "";
        public string Cover = "";      // image url; empty = first photo in the album
        public DateTime Created = DateTime.UtcNow;
        public DateTime Updated = DateTime.UtcNow;
    }

    /// <summary>
    /// A sticker pack made by a user (VIP only by default). The built-in packs are
    /// files that ship with the site and cost nothing to store; a custom pack is
    /// uploads, so it is capped per user and per pack. A pack is private until its
    /// owner shares it, and sharing is what makes it usable in other people's chats.
    /// </summary>
    public sealed class StickerPackRec
    {
        public long Id;
        public long Owner;
        public string Name = "";
        public bool Shared;             // visible to everyone, not just the owner
        public DateTime Created = DateTime.UtcNow;
    }

    /// <summary>
    /// One uploaded sticker. The file lives under data/media/stickers; the message
    /// stores only "u&lt;pack&gt;/&lt;id&gt;", so a sticker in a chat is a few bytes even
    /// though its picture is on disk.
    /// </summary>
    public sealed class StickerRec
    {
        public long Id;
        public long Pack;
        public string File = "";        // /media/stickers/xxxx.png
        public DateTime Created = DateTime.UtcNow;
    }

    public sealed class Playlist
    {
        public long Id;
        public long Owner;
        public string Name = "";
        public List<long> Items = new List<long>();
        public DateTime Created = DateTime.UtcNow;
        public DateTime Updated = DateTime.UtcNow;
    }

    /// <summary>
    /// A third-party app. The client secret is stored hashed: the developer sees
    /// it once, when the app is registered, exactly like an API key anywhere else.
    /// </summary>
    public sealed class App
    {
        public long Id;
        public long Owner;
        public string Name = "";
        public string Description = "";
        public string Icon = "";
        public string Type = "external";   // external | html | swf
        public string Url = "";
        public string ClientId = "";
        public string SecretHash = "";     // HMAC(serverSecret, secret)
        public string Scopes = "";         // comma separated requested scopes
        public bool Published;
        public int Installs;
        // A game that ships with the site. It is a real app - that is how it gets a
        // leaderboard and a catalogue entry - but nobody owns it, nobody may edit or
        // delete it, and it never appears in the app list where "install" would be
        // the wrong verb.
        public bool Builtin;
        public DateTime Created = DateTime.UtcNow;
    }

    /// <summary>
    /// One user's approval of one app: the scopes they agreed to, the one-time
    /// code that is exchanged for a token, and the token itself (hashed).
    /// </summary>
    public sealed class AppGrant
    {
        public long Id;
        public long AppId;
        public long User;
        public string Scopes = "";
        public string Code = "";           // one-time, short lived, empty once used
        public DateTime CodeExpires = DateTime.MinValue;
        public string TokenHash = "";      // HMAC(serverSecret, token)
        public DateTime Created = DateTime.UtcNow;
        public DateTime LastUsed = DateTime.MinValue;
        public bool Revoked;
    }

    /// <summary>One key/value pair an app keeps for one user.</summary>
    public sealed class AppData
    {
        public long Id;
        public long AppId;
        public long User;
        public string Key = "";
        public string Value = "";
        public DateTime Updated = DateTime.UtcNow;
    }

    /// <summary>One entry in an app's leaderboard: a user's best score.</summary>
    public sealed class AppScore
    {
        public long Id;
        public long AppId;
        public long User;
        public long Score;
        public DateTime Updated = DateTime.UtcNow;
    }

    /// <summary>
    /// A named voice room, Discord-style. The row is only the name and the order;
    /// who is inside right now lives in <see cref="CallRegistry"/>, because that is
    /// true only for as long as the browsers stay connected and persisting it would
    /// be a lie after a restart.
    /// </summary>
    /// <summary>
    /// One browser's Web Push subscription. The endpoint is a URL at Google's or
    /// Mozilla's push service; the two keys are what a payload would be encrypted
    /// with, kept so a future version can send one without a schema change.
    /// </summary>
    public sealed class PushSub
    {
        public long Id;
        public long User;
        public string Endpoint = "";
        public string P256dh = "";
        public string Auth = "";
        public string Agent = "";        // short user-agent hint, for the settings list
        public DateTime Created = DateTime.UtcNow;
        public DateTime LastOk = DateTime.MinValue;
        public DateTime LastTry = DateTime.MinValue;
        public int Fails;
    }

    public sealed class Channel
    {
        public long Id;
        public string Name = "";
        public string Topic = "";
        public long CreatedBy;
        public DateTime Created = DateTime.UtcNow;
        public int Position;
    }

        /// <summary>
        /// A story: a photo or a short clip that lives for a while and then goes
        /// away. The file is deleted when it expires, so the storage does not grow
        /// with things nobody can see any more.
        /// </summary>
        public sealed class Story
        {
            public long Id;
            public long Author;
            public string Image = "";      // photo url
            public string Video = "";      // clip url (one of the two is set)
            public string Caption = "";
            public DateTime Created = DateTime.UtcNow;
            public DateTime Expires = DateTime.UtcNow.AddHours(24);
            public List<long> Viewers = new List<long>();
        }

    /// <summary>
    /// Finished call, kept for the history list. Live calls live only in memory.
    /// </summary>
    public sealed class CallRecord
    {
        public long Id;
        public string Kind = "audio";
        public string Room = "";
        public long Initiator;
        public List<long> Participants = new List<long>();
        public DateTime Started = DateTime.UtcNow;
        public DateTime Ended = DateTime.MinValue;
    }

    /// <summary>
    /// An unfinished post. Drafts keep text, video link, visibility, wall/group and
    /// a poll; pictures are deliberately not stored so the JSON tables stay small.
    /// </summary>
    public sealed class Draft
    {
        public long Id;
        public long User;
        public string Body = "";
        public string Video = "";
        public string Visibility = "public";
        public long Wall;
        public long Group;
        public string PollQuestion = "";
        public string PollOptions = "";
        public DateTime Created = DateTime.UtcNow;
        public DateTime Updated = DateTime.UtcNow;
    }

    public sealed class Comment
    {
        public long Id;
        public long Post;
        public long Author;
        public string Body = "";
        public DateTime Created = DateTime.UtcNow;
        public bool Deleted;
    }

    public sealed class FriendLink
    {
        public long From;
        public long To;
        public string Status = "pending"; // pending | accepted | declined | blocked
        public DateTime Created = DateTime.UtcNow;
        public DateTime Updated = DateTime.UtcNow;
    }

    public sealed class Message
    {
        public long Id;
        public long From;
        public long To;
        public string Body = "";
        public string Image = "";      // optional picture / animated GIF, /media/messages/...
        public string Images = "";     // album: extra pictures, one URL per line (Image is the first)
        public string Video = "";      // optional short clip, /media/messages/...
        public string Audio = "";      // optional voice message, /media/messages/...
        public int AudioSec;           // duration of the voice message in seconds
        public long ReplyTo;           // id of the quoted message, 0 = none
        public string Reactions = "";  // see Core/Reactions.cs: "emoji|id,id" per line
        public string FileUrl = "";    // generic attachment, /media/files/...
        public string FileName = "";   // original name, shown in the chat
        public long FileSize;          // bytes, for the download hint
        // a sticker is just a known id ("faces/smile"), not an upload: the files ship
        // with the site, so a message costs a few bytes instead of a few kilobytes
        public string Sticker = "";
        public long ForwardedFrom;     // original author when the message was forwarded, 0 = not forwarded
        public DateTime Created = DateTime.UtcNow;
        public bool Read;
        public bool DeletedByFrom;
        public bool DeletedByTo;
        // "delete for everyone": the text and the files are dropped, and both sides
        // see a placeholder instead. RevokedAt is kept so the UI can say when.
        public bool Revoked;
        public DateTime RevokedAt = DateTime.MinValue;
        public long RevokedBy;
        // pinned inside the conversation; the other side sees the same pin
        public bool Pinned;
        public DateTime PinnedAt = DateTime.MinValue;
        public long PinnedBy;
    }

    /// <summary>
    /// A message waiting for its hour. Text only on purpose: a picture scheduled
    /// for tomorrow would have to keep its file alive until then and collect it if
    /// the row is cancelled, which is a second feature with its own ways of leaking
    /// disk. A quote is a reference, not a file, so it is safe to keep.
    /// </summary>
    public sealed class ScheduledMessage
    {
        public long Id;
        public long From;
        public long To;
        public string Body = "";
        public long ReplyTo;                // 0 = no quote
        public DateTime Created = DateTime.UtcNow;
        public DateTime SendAt = DateTime.UtcNow;
    }

    public sealed class Notification
    {
        public long Id;
        public long User;
        public long Actor;
        public string Type = "system";
        public string Text = "";
        public string Link = "";
        public DateTime Created = DateTime.UtcNow;
        public bool Read;
    }

    public sealed class Group
    {
        public long Id;
        public string Name = "";
        public string Slug = "";
        public string Description = "";
        public string Avatar = "";
        public long Owner;
        public List<long> Members = new List<long>();
        public DateTime Created = DateTime.UtcNow;
        public string Visibility = "public";
        public bool Deleted;

        // communities: who may moderate, who asked to join, and what happens to
        // an ordinary member's post
        public List<long> Editors = new List<long>();
        public List<long> Requests = new List<long>();
        public string PostPolicy = "all";   // all | editors | review
    }

    public sealed class Report
    {        public long Id;
        public string Type = "post";
        public long Target;
        public long Reporter;
        public string Reason = "";
        public DateTime Created = DateTime.UtcNow;
        public string Status = "open"; // open | closed
        public string Note = "";
        public long HandledBy;
        public DateTime HandledAt = DateTime.MinValue;
    }

    /// <summary>
    /// Anonymous note to the operators: a bug report, an idea or a plain message.
    /// Nothing links it to an account — only an optional contact string the sender
    /// typed themselves, plus a hashed IP for abuse handling.
    /// </summary>
    public sealed class Feedback
    {
        public long Id;
        public string Kind = "bug";      // bug | idea | other
        public string Message = "";
        public string Contact = "";      // optional, free text
        public string Page = "";         // route the sender was on, e.g. "#/im/2"
        public string App = "";          // user agent, truncated
        public string IpHash = "";
        public DateTime Created = DateTime.UtcNow;
        public string Status = "new";    // new | read | closed
        public string Note = "";
        public long HandledBy;
        public DateTime HandledAt = DateTime.MinValue;
    }

    /// <summary>
    /// A gift one person sent another. <see cref="Kind"/> is a key of the
    /// built-in catalogue (<see cref="GiftCatalog"/>), so the tile never depends
    /// on an uploaded file.
    /// </summary>
    public sealed class Gift
    {
        public long Id;
        public long From;
        public long To;
        public string Kind = "heart";
        public string Message = "";
        public bool Anonymous;
        public DateTime Created = DateTime.UtcNow;
        public bool Seen;        // the recipient opened the gifts page
        public bool Hidden;      // the recipient removed it from their wall
    }

    public sealed class Meta
    {
        public int Version = 1;        public DateTime Created = DateTime.UtcNow;
        public long NextUserId = 1;
        public long NextPostId = 1;
        public long NextCommentId = 1;
        public long NextMessageId = 1;
        public long NextNotificationId = 1;
        public long NextGroupId = 1;
        public long NextReportId = 1;
        public long NextDraftId = 1;
        public long NextMediaId = 1;
        public long NextPlaylistId = 1;
        public long NextFeedbackId = 1;
        public long NextCallId = 1;
        public long NextGiftId = 1;
        public long NextAlbumId = 1;
        public long NextStoryId = 1;
        public long NextChannelId = 1;
        public long NextAppId = 1;
        public long NextAppGrantId = 1;
        public long NextAppDataId = 1;
        public long NextAppScoreId = 1;
        public long NextPushId = 1;
        public long NextStickerPackId = 1;
        public long NextStickerId = 1;
        public long NextPostEditId = 1;
        public long NextScheduledMessageId = 1;
        public long TotalRegistrations;
        public DateTime LastBackup = DateTime.MinValue;
        public string InstallId = "";
    }
}
