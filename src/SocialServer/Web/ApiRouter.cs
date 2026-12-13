using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using Social.Core;

namespace Social.Web
{
    /// <summary>
    /// All /api/ endpoints. Every authenticated call is HMAC signed and (optionally)
    /// sealed with the session key; bodies are parsed only after the signature checks out.
    /// </summary>
    public sealed partial class ApiRouter
    {
        public const string Version = "1.0.0";

        // Long polls park a thread until something happens. Cap how many may do
        // that at once so a pile of open tabs can never starve the thread pool;
        // the overflow answers immediately with busy=true and the client retries.
        private const int MaxActiveWaits = 48;
        private static int _activeWaits;
        public static int ActiveWaits { get { return _activeWaits; } }

        private bool EnterWait()
        {
            int n = Interlocked.Increment(ref _activeWaits);
            if (n > MaxActiveWaits)
            {
                Interlocked.Decrement(ref _activeWaits);
                return false;
            }
            return true;
        }

        private void ExitWait() { Interlocked.Decrement(ref _activeWaits); }

        private readonly WebServer _web;
        private readonly Config _cfg;
        private readonly SocialStore _store;
        private readonly SessionManager _sessions;
        private readonly StatsStore _stats;
        private readonly CaptchaStore _captcha;
        private readonly MediaStore _media;
        private readonly AiEngine _ai;
        private readonly AiRunner _aiRunner;
        private readonly NonceCache _preAuthNonces = new NonceCache(TimeSpan.FromMinutes(10), 20000);
        private readonly Dictionary<string, ActionWindow> _actions = new Dictionary<string, ActionWindow>(StringComparer.Ordinal);
        private readonly Dictionary<string, ActionWindow> _registerRate = new Dictionary<string, ActionWindow>(StringComparer.Ordinal);
        private readonly Dictionary<string, ActionWindow> _feedbackRate = new Dictionary<string, ActionWindow>(StringComparer.Ordinal);
        private readonly Dictionary<string, ActionWindow> _giftRate = new Dictionary<string, ActionWindow>(StringComparer.Ordinal);
        private readonly object _actionLock = new object();
        private static readonly DateTime StartedUtc = DateTime.UtcNow;

        public ApiRouter(WebServer web, Config cfg, SocialStore store, SessionManager sessions,
                         StatsStore stats, CaptchaStore captcha, MediaStore media, AiEngine ai, AiRunner aiRunner)
        {
            _web = web;
            _cfg = cfg;
            _store = store;
            _sessions = sessions;
            _stats = stats;
            _captcha = captcha;
            _media = media;
            _ai = ai;
            _aiRunner = aiRunner;
        }

        private sealed class ApiCtx
        {
            public HttpRequest Req;
            public HttpResponse Resp;
            public string Ip;
            public string Route;
            public Session Session;
            public User User;
            public bool Encrypted;
            public Dictionary<string, object> Body;
            public Dictionary<string, string> Query;
        }

        private sealed class ApiException : Exception
        {
            public readonly int Status;
            public readonly string Code;
            public ApiException(int status, string code, string message) : base(message)
            {
                Status = status;
                Code = code;
            }
        }

        private sealed class ActionWindow
        {
            public DateTime StartUtc;
            public int Count;
        }

        // ============================================================== entry

        public bool Handle(HttpRequest req, HttpResponse resp, string ip)
        {
            if (req == null || req.Path == null) return false;
            if (!req.Path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) return false;

            string route = req.Path.Substring(5).Trim('/').ToLowerInvariant();
            try
            {
                if (route == "handshake") { HandleHandshake(req, resp); return true; }
                if (route == "health") { HandleHealth(req, resp); return true; }
                // public on purpose: a launcher, a kiosk or a holiday script has no
                // session, and this leaks nothing but the template ids
                if (route == "theme") { HandleTheme(req, resp); return true; }
                if (route == "register") { HandleRegister(req, resp, ip); return true; }
                if (route == "login") { HandleLogin(req, resp, ip); return true; }
                if (route == "guest") { HandleGuest(req, resp, ip); return true; }
                if (route == "recover") { HandleRecover(req, resp, ip); return true; }
                if (route == "feedback") { HandleFeedback(req, resp, ip); return true; }
                if (route == "apps/token") { HandleAppToken(req, resp); return true; }
                // an external app cannot sign our requests, so it gets its own
                // plain-JSON surface authenticated by a bearer token
                if (route.StartsWith("app/", StringComparison.Ordinal))
                    return HandleAppRequest(req, resp, ip, route);

                return HandleAuthenticated(req, resp, ip, route);
            }
            catch (ApiException ex)
            {
                FailPlain(resp, ex.Status, ex.Code, ex.Message, 0);
                return true;
            }
            catch (JsonException ex)
            {
                Log.Warn("API", "bad json from " + ip + ": " + ex.Message);
                FailPlain(resp, 400, "bad-json", "Malformed JSON", 0);
                return true;
            }
            catch (Exception ex)
            {
                _stats.OnApiError();
                Log.Error("API", req.Method + " " + req.Path + " from " + ip + " crashed: " + ex);
                FailPlain(resp, 500, "internal", "Internal server error", 0);
                return true;
            }
        }

        // ========================================================= handshake

        private void HandleHandshake(HttpRequest req, HttpResponse resp)
        {
            if (!IsMethod(req, "GET", "POST")) throw new ApiException(405, "method", "GET only");

            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("version", Version);
            b.Prop("scheme", Crypto.Scheme);
            b.Prop("kdf", "pbkdf2-sha256");
            b.Prop("kdfIterations", _cfg.KdfIterations);
            b.Prop("serverTime", Util.Iso(DateTime.UtcNow));
            b.Prop("serverTimeUnix", Util.UnixNow());
            b.Prop("encryptApi", _cfg.EncryptApi);
            b.Prop("captchaRequired", _cfg.RequireCaptcha);
            b.Prop("userCount", _store.CountUsers());
            b.Prop("firstUserAdmin", _cfg.FirstUserAdmin);
            b.Name("site").Raw(SiteJson());

            if (_cfg.RequireCaptcha)
            {
                CaptchaChallenge c = _captcha.New();
                b.Name("captcha").BeginObject()
                    .Prop("id", c.Id)
                    .Prop("svg", c.Svg)
                    .Prop("ttl", 300)
                    .EndObject();
            }
            else b.Name("captcha").Null();

            b.EndObject();
            _web.SendJson(req, resp, 200, b.ToString());
        }

        private string SiteJson()
        {
            JsonBuilder b = new JsonBuilder(1024);
            b.BeginObject();
            b.Prop("name", _cfg.SiteName);
            b.Prop("shortName", _cfg.SiteShort);
            b.Prop("tagline", _cfg.SiteTagline);
            b.Prop("description", _cfg.SiteDescription);
            b.Prop("baseUrl", _cfg.BaseUrl);
            b.Prop("registration", _cfg.Registration);
            b.Prop("inviteOnly", _cfg.InviteOnly);
            b.Prop("accountsPerIp", _cfg.AccountsPerIp);
            b.Prop("guestMode", _cfg.GuestOnBoard(_web != null && _web.IsAdminBoard));
            b.Prop("kioskMode", _cfg.KioskMode && _cfg.GuestOnBoard(_web != null && _web.IsAdminBoard));
            b.Prop("guestPasswordRequired", _cfg.GuestPasswordRequired);
            b.Prop("kioskIdleSec", _cfg.KioskIdleSec);
            // tells the SPA whether the admin board is reachable from this origin
            b.Prop("adminBoard", _web != null && _web.IsAdminBoard);
            b.Prop("adminPort", _cfg.AdminEnabled ? _cfg.AdminPort : 0);
            b.Prop("defaultLanguage", _cfg.DefaultLanguage);
            b.Prop("defaultTheme", _cfg.DefaultTheme);
            b.Prop("skin", _cfg.EffectiveSkin());
            b.Prop("skinLocked", _cfg.SkinLocked);
            b.Prop("skinSchedule", _cfg.SkinSchedule);
            b.Prop("effectsEnabled", _cfg.EffectsEnabled);
            b.Prop("font", _cfg.Font);
            b.Name("fonts").BeginArray();
            for (int i = 0; i < Config.Fonts.Length; i++) b.Str(Config.Fonts[i]);
            b.EndArray();
            b.Prop("soundPack", _cfg.SoundPack);
            b.Name("soundPacks").BeginArray();
            for (int i = 0; i < Config.SoundPacks.Length; i++) b.Str(Config.SoundPacks[i]);
            b.EndArray();
            b.Name("skins").BeginArray();
            for (int i = 0; i < Config.Skins.Length; i++) b.Str(Config.Skins[i]);
            b.EndArray();
            // the effect each template ships with, so the client can apply one
            // without hardcoding the pairing in two places
            b.Name("skinEffects").BeginObject();
            for (int i = 0; i < Config.Skins.Length; i++)
                b.Prop(Config.Skins[i], Config.DefaultEffect(Config.Skins[i]));
            b.EndObject();
            b.Prop("defaultSound", _cfg.DefaultSound);
            b.Prop("motd", _cfg.Motd);
            b.Prop("footer", _cfg.Footer);
            b.Prop("supportEmail", _cfg.SupportEmail);
            b.Prop("version", Version);
            b.Prop("onlineWindowSec", _cfg.OnlineWindowSec);
            b.Prop("refreshMs", _cfg.RefreshMs);
            b.Prop("liveNotifications", _cfg.LiveNotifications);
            b.Prop("notifyWaitSec", _cfg.NotifyWaitSec);
            b.Prop("maxPostLength", _cfg.MaxPostLength);
            b.Prop("maxCommentLength", _cfg.MaxCommentLength);
            b.Prop("maxMessageLength", _cfg.MaxMessageLength)
                .Prop("maxMessageImageKB", _cfg.MaxMessageImageKB)
                .Prop("scheduleMaxPerUser", _cfg.ScheduleMaxPerUser)
                .Prop("scheduleMaxDays", _cfg.ScheduleMaxDays)
                .Prop("maxVoiceSec", _cfg.MaxVoiceSec)
                .Prop("maxFileKB", _cfg.MaxFileKB)
                .Prop("maxAudioKB", _cfg.MaxAudioKB)
                .Prop("maxVideoKB", _cfg.MaxVideoKB)
                .Prop("maxAudioFiles", _cfg.MaxAudioFiles)
                .Prop("maxVideoFiles", _cfg.MaxVideoFiles)
                .Prop("feedbackPerHour", _cfg.FeedbackPerHour)
                .Prop("maxCallMembers", _cfg.MaxCallMembers)
                .Prop("callStun", _cfg.CallStun)
                // TURN is what makes a call work through a symmetric NAT, so the
                // SPA has to know whether a relay exists before it can explain a
                // failure honestly. The credentials are meant for the browsers.
                .Prop("callTurn", _cfg.CallTurn)
                .Prop("callTurnUser", _cfg.CallTurnUser)
                .Prop("callTurnPass", _cfg.CallTurnPass)
                .Prop("callIcePolicy", _cfg.CallIcePolicy)
                .Prop("giftPerHour", _cfg.GiftPerHour)
                .Prop("maxGiftMessage", _cfg.MaxGiftMessage)
                .Prop("giftsEnabled", _cfg.GiftsEnabled)
                .Prop("gamesEnabled", GamesAvailable())
                .Prop("miniGames", _cfg.MiniGames)
                .Prop("stickersEnabled", _cfg.StickersEnabled)
                // custom packs: whether the feature is on, whether it is a VIP perk,
                // and the caps - the client shows the right state without guessing
                .Prop("customStickers", _cfg.CustomStickers)
                .Prop("stickersVipOnly", _cfg.StickersVipOnly)
                .Prop("stickerPacksPerUser", _cfg.StickerPacksPerUser)
                .Prop("stickersPerPack", _cfg.StickersPerPack)
                .Prop("maxStickerKB", _cfg.MaxStickerKB)
                .Prop("allowAccountDelete", _cfg.AllowAccountDelete)
                .Prop("maxGameKB", _cfg.MaxGameKB)
                .Prop("maxGameFiles", _cfg.MaxGameFiles)
                .Prop("storiesEnabled", _cfg.StoriesEnabled)
                .Prop("storyHours", _cfg.StoryHours)
                .Prop("maxStoryKB", _cfg.MaxStoryKB)
                .Prop("maxStoryVideoKB", _cfg.MaxStoryVideoKB)
                .Prop("maxStoryCaption", _cfg.MaxStoryCaption)
                .Prop("maxMessageVideoKB", _cfg.MaxMessageVideoKB);
            b.Prop("maxStatusLength", _cfg.MaxStatusLength);
            b.Prop("maxBioLength", _cfg.MaxBioLength);
            b.Prop("maxNameLength", _cfg.MaxNameLength);
            b.Prop("maxAvatarKB", _cfg.MaxAvatarKB);
            b.Prop("maxPostImageKB", _cfg.MaxPostImageKB);
            // peer file transfer: the SPA needs the ceiling and the chunk size up front
            b.Prop("transfersEnabled", _cfg.MaxTransferMB > 0);            b.Prop("maxTransferMB", _cfg.MaxTransferMB);
            b.Prop("transferChunkKB", _cfg.TransferChunkKB);
            b.Prop("transferTtlMin", _cfg.TransferTtlMin);
            // push: the SPA needs the switch and the VAPID key before it can subscribe
            b.Prop("pushEnabled", _cfg.PushEnabled && WebPush.Supported);
            b.Prop("pushKey", _cfg.PushEnabled && WebPush.Supported ? WebPush.PublicKeyBase64Url() : "");
            b.Prop("allowSounds", _cfg.AllowSounds);
            b.Name("themes").BeginArray();
            string[] themes = _cfg.Themes();
            for (int i = 0; i < themes.Length; i++) b.Str(themes[i]);
            b.EndArray();
            b.Name("languages").BeginArray();
            b.Str("ru"); b.Str("en"); b.Str("uk"); b.Str("lt");
            b.EndArray();
            // achievement catalogue: id -> icon, so the SPA never hardcodes it
            b.Name("badges").BeginArray();
            for (int i = 0; i < Badges.All.Length; i++)
            {
                b.BeginObject();
                b.Prop("id", Badges.All[i].Id);
                b.Prop("icon", Badges.All[i].Icon);
                b.Prop("manual", Badges.All[i].Manual);
                b.EndObject();
            }
            b.EndArray();
            // gift catalogue: key -> icon/colour, so the picker needs no extra request
            b.Name("gifts").BeginArray();
            List<GiftKind> giftKinds = GiftCatalog.List();
            for (int i = 0; i < giftKinds.Count; i++)
            {
                b.BeginObject();
                b.Prop("key", giftKinds[i].Key);
                b.Prop("icon", giftKinds[i].Icon);
                b.Prop("color", giftKinds[i].Color);
                b.EndObject();
            }
            b.EndArray();
            b.EndObject();
            return b.ToString();
        }

        private void HandleHealth(HttpRequest req, HttpResponse resp)
        {
            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("status", _store.IsReadOnly ? "degraded" : "ok");
            b.Prop("version", Version);
            b.Prop("uptimeSec", (long)(DateTime.UtcNow - StartedUtc).TotalSeconds);
            b.Prop("users", _store.CountUsers());
            b.Prop("online", _store.CountOnline(_cfg.OnlineWindowSec));
            b.Prop("storageReadOnly", _store.IsReadOnly);
            b.Prop("lastSave", _store.LastSaveUtc == DateTime.MinValue ? "" : Util.Iso(_store.LastSaveUtc));
            b.Prop("serverTime", Util.Iso(DateTime.UtcNow));
            b.EndObject();
            _web.SendJson(req, resp, 200, b.ToString());
        }

        // =========================================================== feedback

        /// <summary>
        /// Anonymous note to the operators. Deliberately public and plain-text: the
        /// login screen has no session key yet, and a bug report should never require
        /// an account. A honeypot field, a per-IP rate limit and a length cap keep it
        /// from being an open relay.
        /// </summary>
        private void HandleFeedback(HttpRequest req, HttpResponse resp, string ip)
        {
            if (!IsMethod(req, "POST")) throw new ApiException(405, "method", "POST only");
            if (!AllowFeedback(ip)) throw new ApiException(429, "slow-down", "Too many messages from this address");

            Dictionary<string, object> body = ReadBody(req, null, false);

            // bots fill every field they see; humans leave this one alone
            string trap = Json.GetString(body, "website", "");
            string message = Util.CleanText(Json.GetString(body, "message", ""), 2000);
            if (trap.Length > 0)
            {
                JsonBuilder ok = new JsonBuilder(32);
                ok.BeginObject().Prop("ok", true).EndObject();
                _web.SendJson(req, resp, 200, ok.ToString());
                return;
            }
            if (message.Length < 3) throw new ApiException(400, "empty", "Please describe the problem");

            string kind = Json.GetString(body, "kind", "other").Trim().ToLowerInvariant();
            if (kind != "bug" && kind != "idea" && kind != "other") kind = "other";
            string contact = Util.SingleLine(Json.GetString(body, "contact", ""), 120);
            string page = Util.SingleLine(Json.GetString(body, "page", ""), 120);
            string app = Util.SingleLine(req.Header("User-Agent") ?? "", 160);

            Feedback f = _store.AddFeedback(kind, message, contact, page, app,
                Crypto.HashIp(ip, _cfg.ServerSecret));
            Log.Info("FEEDBACK", "#" + f.Id + " (" + kind + ") from " + ip);

            JsonBuilder b = new JsonBuilder(64);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("id", f.Id);
            b.EndObject();
            _web.SendJson(req, resp, 200, b.ToString());
        }

        // ========================================================== register
        private void HandleRegister(HttpRequest req, HttpResponse resp, string ip)
        {
            if (!IsMethod(req, "POST")) throw new ApiException(405, "method", "POST only");
            if (!_cfg.Registration) throw new ApiException(403, "registration-closed", "Registration is closed");
            if (_web.AuthBlocked(ip)) throw new ApiException(429, "locked", "Too many attempts, try later");
            if (!AllowRegister(ip)) throw new ApiException(429, "rate-limit", "Too many registrations from this address");

            string username = Util.NormalizeUsername(req.Header("X-Auth-User"));
            string verifier = req.Header("X-Auth-Verifier");
            string salt = req.Header("X-Auth-Salt");
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(verifier) || string.IsNullOrEmpty(salt))
                throw new ApiException(400, "auth-headers", "Missing authentication headers");
            if (!Util.IsValidUsername(username, _cfg.MaxUsernameLength))
                throw new ApiException(400, "bad-username", "Username must be 3-" + _cfg.MaxUsernameLength + " letters, digits, _ or .");
            if (!Crypto.IsHex(verifier, 64, 64)) throw new ApiException(400, "bad-verifier", "Bad verifier");
            if (!Crypto.IsHex(salt, 32, 32)) throw new ApiException(400, "bad-salt", "Bad salt");
            if (_store.UsernameExists(username)) throw new ApiException(409, "username-taken", "This username is already taken");

            byte[] k0 = Crypto.DeriveKey(verifier, salt, _cfg.KdfIterations);
            VerifySigned(req, k0, "reg", ip);

            Dictionary<string, object> body = DecryptBody(req, k0);
            if (_cfg.RequireCaptcha)
            {
                string capId = Json.GetString(body, "captchaId", "");
                string cap = Json.GetString(body, "captcha", "");
                if (!_captcha.Validate(capId, cap)) throw new ApiException(400, "captcha", "Wrong captcha code");
            }
            if (_cfg.InviteOnly)
            {
                // An empty configured code closes registration rather than opening it:
                // FixedEquals("", "") is true, so the old check let anybody in with an
                // empty invite box the moment an operator ticked "invite only" without
                // also setting a code - which the panel had no field for.
                string invite = Json.GetString(body, "invite", "").Trim();
                if (_cfg.InviteCode.Length == 0 || !Crypto.FixedEquals(invite, _cfg.InviteCode))
                    throw new ApiException(403, "invite", "An invite code is required");
            }

            string displayName = Json.GetString(body, "displayName", username);
            string role = (_store.CountUsers() == 0 && _cfg.FirstUserAdmin) ? "admin" : "user";
            string recovery = Crypto.NewRecoveryCode();
            string ipHash = Crypto.HashIp(ip, _cfg.ServerSecret);

            // One address may hold a few accounts, not an unlimited supply of them.
            // Checked here, after the cheap validations and the signature, so a bot
            // cannot learn the limit by hammering the endpoint with garbage.
            if (_cfg.AccountsPerIp > 0 && _store.CountUsersByIp(ipHash) >= _cfg.AccountsPerIp)
            {
                Log.Warn("AUTH", "register refused from " + ip + ": " + _cfg.AccountsPerIp +
                                 " accounts already use this address");
                throw new ApiException(403, "ip-limit",
                    "This address already has the maximum number of accounts");
            }

            User user;
            try
            {
                user = _store.CreateUser(username, displayName, verifier, recovery, role, ipHash);
            }
            catch (StoreReadOnlyException ex)
            {
                throw new ApiException(503, "read-only", ex.Message);
            }
            if (user == null) throw new ApiException(409, "username-taken", "This username is already taken");

            _stats.OnRegistration();
            _stats.OnLogin();
            _web.ClearAuthFailures(ip);
            Log.Info("AUTH", "register @" + user.Username + " #" + user.Id + " from " + ip + " role=" + user.Role);

            string sessionSalt = Crypto.RandomHex(Crypto.SaltBytes);
            byte[] sessionKey = Crypto.DeriveKey(verifier, sessionSalt, _cfg.KdfIterations);
            Session session = _sessions.Create(user.Id, sessionKey, ipHash, UaHash(req), ip);
            SetSessionCookie(req, resp, session);

            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("sessionSalt", sessionSalt);
            b.Prop("recoveryCode", recovery);
            b.Name("user").Raw(UserView(user, user, true));
            b.Name("site").Raw(SiteJson());
            b.Name("me").Raw(MeView(user, session));
            b.EndObject();
            SendSealedKey(req, resp, k0, 200, b.ToString());
        }

        // ============================================================= login

        private void HandleLogin(HttpRequest req, HttpResponse resp, string ip)
        {
            if (!IsMethod(req, "POST")) throw new ApiException(405, "method", "POST only");
            if (_web.AuthBlocked(ip)) throw new ApiException(429, "locked", "Too many attempts, try later");

            string username = Util.NormalizeUsername(req.Header("X-Auth-User"));
            string verifier = req.Header("X-Auth-Verifier");
            string salt = req.Header("X-Auth-Salt");
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(verifier) || string.IsNullOrEmpty(salt))
                throw new ApiException(400, "auth-headers", "Missing authentication headers");
            if (!Crypto.IsHex(verifier, 64, 64)) throw new ApiException(400, "bad-verifier", "Bad verifier");
            if (!Crypto.IsHex(salt, 32, 32)) throw new ApiException(400, "bad-salt", "Bad salt");
            if (_web.AccountBlocked(username))
                throw new ApiException(429, "locked", "Too many attempts at this account, try later");

            User user = _store.FindUser(username);
            if (user == null || user.Deleted)
            {
                _web.RegisterAuthFailure(ip, username);
                throw new ApiException(401, "bad-credentials", "Wrong username or password");
            }

            byte[] k0 = Crypto.DeriveKey(verifier, salt, _cfg.KdfIterations);
            try { VerifySigned(req, k0, "login", ip); }
            catch (ApiException) { _web.RegisterAuthFailure(ip, username); throw; }

            if (!_store.CheckVerifier(user, verifier))
            {
                _web.RegisterAuthFailure(ip, username);
                _store.MarkUserDirty(user);
                Log.Warn("AUTH", "failed login @" + user.Username + " from " + ip);
                throw new ApiException(401, "bad-credentials", "Wrong username or password");
            }

            Dictionary<string, object> body = DecryptBody(req, k0);
            if (_cfg.RequireCaptcha && _web.AuthFailureCount(ip) >= 3)
            {
                string capId = Json.GetString(body, "captchaId", "");
                string cap = Json.GetString(body, "captcha", "");
                if (!_captcha.Validate(capId, cap)) throw new ApiException(400, "captcha", "Wrong captcha code");
            }

            if (user.Banned && user.BannedUntil != DateTime.MinValue && user.BannedUntil <= DateTime.UtcNow)
            {
                user.Banned = false;
                user.BanReason = "";
                user.BannedUntil = DateTime.MinValue;
            }
            if (user.Banned)
            {
                JsonBuilder banned = new JsonBuilder(512);
                banned.BeginObject();
                banned.Prop("ok", false);
                banned.Prop("error", "banned");
                banned.Prop("message", string.IsNullOrEmpty(user.BanReason) ? "This account is blocked" : user.BanReason);
                banned.Prop("until", user.BannedUntil == DateTime.MinValue ? "" : Util.Iso(user.BannedUntil));
                banned.EndObject();
                SendSealedKey(req, resp, k0, 403, banned.ToString());
                return;
            }

            user.LastLogin = DateTime.UtcNow;
            user.LastSeen = DateTime.UtcNow;
            user.LoginCount++;
            user.IpHash = Crypto.HashIp(ip, _cfg.ServerSecret);
            _store.MarkUserDirty(user);
            _stats.OnLogin();
            _web.ClearAuthFailures(ip);
            GrantBadges(user);

            string sessionSalt = Crypto.RandomHex(Crypto.SaltBytes);
            byte[] sessionKey = Crypto.DeriveKey(verifier, sessionSalt, _cfg.KdfIterations);
            Session session = _sessions.Create(user.Id, sessionKey, user.IpHash, UaHash(req), ip);
            SetSessionCookie(req, resp, session);
            Log.Info("AUTH", "login @" + user.Username + " #" + user.Id + " from " + ip);

            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("sessionSalt", sessionSalt);
            b.Name("user").Raw(UserView(user, user, true));
            b.Name("site").Raw(SiteJson());
            b.Name("me").Raw(MeView(user, session));
            b.EndObject();
            SendSealedKey(req, resp, k0, 200, b.ToString());
        }

        // ============================================================= guest

        // The verifier is derived from the guest password with the same PBKDF2
        // recipe as a real account, using this fixed pseudo-username.
        private const string GuestUser = "__guest__";

        /// <summary>
        /// Issues a read-only session for a visitor without an account. The key is
        /// derived from the guest secret exactly like a login key, so the transport
        /// stays signed and sealed; the session itself carries no user id and the
        /// router refuses every write on it.
        /// </summary>
        private void HandleGuest(HttpRequest req, HttpResponse resp, string ip)
        {
            if (!IsMethod(req, "POST")) throw new ApiException(405, "method", "POST only");
            if (!_cfg.GuestOnBoard(_web != null && _web.IsAdminBoard))
                throw new ApiException(403, "guest-off", "Guest access is switched off here");
            if (_web.AuthBlocked(ip)) throw new ApiException(429, "locked", "Too many attempts, try later");

            string verifier = req.Header("X-Auth-Guest");
            string salt = req.Header("X-Auth-Salt");
            if (string.IsNullOrEmpty(verifier) || string.IsNullOrEmpty(salt))
                throw new ApiException(400, "auth-headers", "Missing authentication headers");
            if (!Crypto.IsHex(verifier, 64, 64)) throw new ApiException(400, "bad-verifier", "Bad verifier");
            if (!Crypto.IsHex(salt, 32, 32)) throw new ApiException(400, "bad-salt", "Bad salt");

            byte[] k0 = Crypto.DeriveKey(verifier, salt, _cfg.KdfIterations);
            try { VerifySigned(req, k0, "guest", ip); }
            catch (ApiException) { _web.RegisterAuthFailure(ip); throw; }

            if (_cfg.GuestPasswordRequired)
            {
                byte[] vsalt = Encoding.UTF8.GetBytes("social.login.v1|" + GuestUser);
                string expected = Crypto.Hex(Crypto.Pbkdf2(
                    Encoding.UTF8.GetBytes(_cfg.GuestPassword), vsalt, _cfg.KdfIterations, 32));
                if (!Crypto.FixedEquals(expected, verifier))
                {
                    _web.RegisterAuthFailure(ip);
                    Log.Warn("AUTH", "failed guest entry from " + ip);
                    throw new ApiException(401, "bad-guest-password", "Wrong guest password");
                }
            }

            _web.ClearAuthFailures(ip);
            string sessionSalt = Crypto.RandomHex(Crypto.SaltBytes);
            byte[] sessionKey = Crypto.DeriveKey(verifier, sessionSalt, _cfg.KdfIterations);
            Session session = _sessions.CreateGuest(sessionKey, Crypto.HashIp(ip, _cfg.ServerSecret), UaHash(req), ip);
            SetSessionCookie(req, resp, session);
            Log.Info("AUTH", "guest session from " + ip);

            JsonBuilder b = new JsonBuilder(2048);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("sessionSalt", sessionSalt);
            b.Prop("guest", true);
            b.Name("me").Raw(GuestMeJson());
            b.Name("site").Raw(SiteJson());
            b.EndObject();
            SendSealedKey(req, resp, k0, 200, b.ToString());
        }

        private string GuestMeJson()
        {
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("guest", true);
            b.Prop("kiosk", _cfg.KioskMode);
            b.EndObject();
            return b.ToString();
        }

        // =========================================================== recover

        private void HandleRecover(HttpRequest req, HttpResponse resp, string ip)
        {
            if (!IsMethod(req, "POST")) throw new ApiException(405, "method", "POST only");
            if (_web.AuthBlocked(ip)) throw new ApiException(429, "locked", "Too many attempts, try later");

            string username = Util.NormalizeUsername(req.Header("X-Auth-User"));
            string recovery = req.Header("X-Auth-Recover");
            string salt = req.Header("X-Auth-Salt");
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(recovery) || string.IsNullOrEmpty(salt))
                throw new ApiException(400, "auth-headers", "Missing authentication headers");
            if (!Crypto.IsHex(salt, 32, 32)) throw new ApiException(400, "bad-salt", "Bad salt");

            User user = _store.FindUser(username);
            if (user == null || user.Deleted)
            {
                _web.RegisterAuthFailure(ip);
                throw new ApiException(401, "bad-recovery", "Wrong recovery code");
            }

            string code = recovery.Trim().ToUpperInvariant();
            byte[] k0 = Crypto.DeriveKey(code, salt, _cfg.KdfIterations);
            try { VerifySigned(req, k0, "rec", ip); }
            catch (ApiException) { _web.RegisterAuthFailure(ip); throw; }

            if (!_store.CheckRecovery(user, code))
            {
                _web.RegisterAuthFailure(ip);
                Log.Warn("AUTH", "failed recovery @" + user.Username + " from " + ip);
                throw new ApiException(401, "bad-recovery", "Wrong recovery code");
            }

            Dictionary<string, object> body = DecryptBody(req, k0);
            string newVerifier = Json.GetString(body, "newVerifier", "");
            if (!Crypto.IsHex(newVerifier, 64, 64)) throw new ApiException(400, "bad-verifier", "Bad verifier");

            string newRecovery = Crypto.NewRecoveryCode();
            _store.SetVerifier(user, newVerifier);
            _store.SetRecovery(user, newRecovery);
            _sessions.RemoveForUser(user.Id, null);
            _web.ClearAuthFailures(ip);
            Log.Info("AUTH", "password recovered @" + user.Username + " #" + user.Id + " from " + ip);

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Prop("ok", true);
            b.Prop("recoveryCode", newRecovery);
            b.EndObject();
            SendSealedKey(req, resp, k0, 200, b.ToString());
        }

        // ===================================================== authenticated

        private bool HandleAuthenticated(HttpRequest req, HttpResponse resp, string ip, string route)
        {
            string sid = req.Cookie(_cfg.CookieName);
            Session session = _sessions.Get(sid);
            if (session == null)
            {
                FailPlain(resp, 401, "auth-required", "Please sign in", 0);
                return true;
            }

            User user;
            if (session.IsGuest)
            {
                // A throwaway viewer with id 0. Every read rule already treats an
                // unknown viewer as a stranger, so private rows stay hidden, and the
                // dispatch whitelist below refuses anything that would write.
                user = new User();
                user.Id = 0;
                user.Username = "guest";
            }
            else
            {
                user = _store.FindUser(session.UserId);
                if (user == null || user.Deleted)
                {
                    _sessions.Remove(sid);
                    FailPlain(resp, 401, "auth-required", "Please sign in", 0);
                    return true;
                }
                if (user.Banned && (user.BannedUntil == DateTime.MinValue || user.BannedUntil > DateTime.UtcNow))
                {
                    FailPlain(resp, 403, "banned", string.IsNullOrEmpty(user.BanReason) ? "Account blocked" : user.BanReason, 0);
                    return true;
                }
            }

            bool encrypted = string.Equals(req.Header("X-Api-Enc") ?? "", "1", StringComparison.Ordinal);
            if (_cfg.EncryptApi && !encrypted)
            {
                FailPlain(resp, 400, "encryption-required", "Encrypted API requests are required", 0);
                return true;
            }

            try
            {
                VerifySigned(req, session.Key, "sess:" + session.Id, ip);
            }
            catch (ApiException ex)
            {
                if (ex.Code == "bad-signature" || ex.Code == "replay" || ex.Code == "stale")
                    Log.Warn("SEC", "rejected " + req.Method + " " + req.Path + " from " + ip + ": " + ex.Code);
                FailPlain(resp, ex.Status, ex.Code, ex.Message, 0);
                return true;
            }

            ApiCtx ctx = new ApiCtx();
            ctx.Req = req;
            ctx.Resp = resp;
            ctx.Ip = ip;
            ctx.Route = route;
            ctx.Session = session;
            ctx.User = user;
            ctx.Encrypted = encrypted;
            ctx.Query = HttpRequest.ParseQuery(req.Query);

            try
            {
                ctx.Body = ReadBody(req, session.Key, encrypted);
            }
            catch (ApiException ex)
            {
                SendError(ctx, ex.Status, ex.Code, ex.Message);
                return true;
            }

            _sessions.Touch(session, Crypto.HashIp(ip, _cfg.ServerSecret), UaHash(req));
            if (!session.IsGuest) _store.TouchUser(user);

            try
            {
                Dispatch(ctx);
            }
            catch (ApiException ex)
            {
                SendError(ctx, ex.Status, ex.Code, ex.Message);
            }
            catch (StoreReadOnlyException ex)
            {
                SendError(ctx, 503, "read-only", ex.Message);
            }
            catch (JsonException ex)
            {
                SendError(ctx, 400, "bad-json", ex.Message);
            }
            catch (Exception ex)
            {
                _stats.OnApiError();
                Log.Error("API", route + " for @" + user.Username + " crashed: " + ex);
                SendError(ctx, 500, "internal", "Internal server error");
            }
            return true;
        }

        // Everything a guest may look at. Writes are never on the list, so the
        // check below is a whitelist rather than a growing blocklist.
        private static readonly string[] GuestRoutes = new string[]
        {
            "me", "feed", "wall", "post", "comments", "likes",
            "profile", "people", "search", "search/posts", "search/all",
            "photos", "tag", "tags", "media", "playlists", "playlist",
            "games", "game", "gifts", "friends",
            "groups", "group", "group/feed",
            "albums", "album", "stories", "story",
            "stats", "online", "apps"
        };

        private static bool GuestMayRead(ApiCtx ctx)
        {
            if (!string.Equals(ctx.Req.Method, "GET", StringComparison.OrdinalIgnoreCase)) return false;
            for (int i = 0; i < GuestRoutes.Length; i++)
                if (GuestRoutes[i] == ctx.Route) return true;
            return false;
        }

        private void Dispatch(ApiCtx ctx)
        {
            string r = ctx.Route;
            string m = ctx.Req.Method;

            if (ctx.Session.IsGuest && !GuestMayRead(ctx))
                throw new ApiException(403, "guest-readonly", "Guests may browse, but not change anything");

            if (r == "me") { RequireMethod(m, "GET"); HandleMe(ctx); return; }
            if (r == "logout") { RequireMethod(m, "POST"); HandleLogout(ctx); return; }
            if (r == "settings") { HandleSettings(ctx); return; }
            if (r == "password") { RequireMethod(m, "POST"); HandlePassword(ctx); return; }
            if (r == "account/delete") { RequireMethod(m, "POST"); HandleAccountDelete(ctx); return; }
            if (r == "feed") { RequireMethod(m, "GET"); HandleFeed(ctx); return; }
            if (r == "wall") { RequireMethod(m, "GET"); HandleWall(ctx); return; }
            if (r == "post") { HandlePost(ctx); return; }
            if (r == "post/delete") { RequireMethod(m, "POST"); HandlePostDelete(ctx); return; }
            if (r == "post/edit") { RequireMethod(m, "POST"); HandlePostEdit(ctx); return; }
            if (r == "post/edits") { RequireMethod(m, "GET"); HandlePostEdits(ctx); return; }
            if (r == "post/pin") { RequireMethod(m, "POST"); HandlePostPin(ctx); return; }
            if (r == "likes") { RequireMethod(m, "GET"); HandleLikes(ctx); return; }
            if (r == "poll") { RequireMethod(m, "POST"); HandlePollVote(ctx); return; }
            if (r == "reaction") { RequireMethod(m, "POST"); HandlePostReact(ctx); return; }
            if (r == "post/repost") { RequireMethod(m, "POST"); HandlePostRepost(ctx); return; }
            if (r == "photos") { RequireMethod(m, "GET"); HandlePhotos(ctx); return; }
            if (r == "like") { RequireMethod(m, "POST"); HandleLike(ctx); return; }
            if (r == "bookmarks") { RequireMethod(m, "GET"); HandleBookmarks(ctx); return; }
            if (r == "bookmark") { RequireMethod(m, "POST"); HandleBookmark(ctx); return; }
            if (r == "comments") { RequireMethod(m, "GET"); HandleComments(ctx); return; }
            if (r == "comment") { RequireMethod(m, "POST"); HandleComment(ctx); return; }
            if (r == "comment/delete") { RequireMethod(m, "POST"); HandleCommentDelete(ctx); return; }
            if (r == "profile") { HandleProfile(ctx); return; }
            if (r == "avatar") { RequireMethod(m, "POST"); HandleAvatar(ctx); return; }
            if (r == "profile/cover") { RequireMethod(m, "POST"); HandleCover(ctx); return; }
            if (r == "people") { RequireMethod(m, "GET"); HandlePeople(ctx); return; }
            if (r == "search") { RequireMethod(m, "GET"); HandleSearch(ctx); return; }
            if (r == "search/posts") { RequireMethod(m, "GET"); HandleSearchPosts(ctx); return; }
            if (r == "search/all") { RequireMethod(m, "GET"); HandleSearchAll(ctx); return; }
            if (r == "drafts") { RequireMethod(m, "GET"); HandleDrafts(ctx); return; }
            if (r == "drafts/save") { RequireMethod(m, "POST"); HandleDraftSave(ctx); return; }
            if (r == "drafts/delete") { RequireMethod(m, "POST"); HandleDraftDelete(ctx); return; }
            if (r == "media") { RequireMethod(m, "GET"); HandleMedia(ctx); return; }
            if (r == "media/upload") { RequireMethod(m, "POST"); HandleMediaUpload(ctx); return; }
            if (r == "media/delete") { RequireMethod(m, "POST"); HandleMediaDelete(ctx); return; }
            if (r == "media/edit") { RequireMethod(m, "POST"); HandleMediaEdit(ctx); return; }
            if (r == "media/save") { RequireMethod(m, "POST"); HandleMediaSave(ctx); return; }
            if (r == "playlists") { RequireMethod(m, "GET"); HandlePlaylists(ctx); return; }
            if (r == "playlist") { RequireMethod(m, "GET"); HandlePlaylist(ctx); return; }
            if (r == "playlist/save") { RequireMethod(m, "POST"); HandlePlaylistSave(ctx); return; }
            if (r == "playlist/delete") { RequireMethod(m, "POST"); HandlePlaylistDelete(ctx); return; }
            if (r == "playlist/item") { RequireMethod(m, "POST"); HandlePlaylistItem(ctx); return; }
            if (r == "call/start") { RequireMethod(m, "POST"); HandleCallStart(ctx); return; }
            if (r == "call/answer") { RequireMethod(m, "POST"); HandleCallAnswer(ctx); return; }
            if (r == "call/leave") { RequireMethod(m, "POST"); HandleCallLeave(ctx); return; }
            if (r == "call/signal") { RequireMethod(m, "POST"); HandleCallSignal(ctx); return; }
            if (r == "call/media") { RequireMethod(m, "POST"); HandleCallMedia(ctx); return; }
            if (r == "call/wait") { RequireMethod(m, "GET"); HandleCallWait(ctx); return; }
            if (r == "call/active") { RequireMethod(m, "GET"); HandleCallActive(ctx); return; }
            if (r == "call/history") { RequireMethod(m, "GET"); HandleCallHistory(ctx); return; }

            if (r == "channels") { RequireMethod(m, "GET"); HandleChannels(ctx); return; }
            if (r == "channel/create") { RequireMethod(m, "POST"); HandleChannelCreate(ctx); return; }
            if (r == "channel/edit") { RequireMethod(m, "POST"); HandleChannelEdit(ctx); return; }
            if (r == "channel/delete") { RequireMethod(m, "POST"); HandleChannelDelete(ctx); return; }

            if (r == "apps") { RequireMethod(m, "GET"); HandleApps(ctx); return; }
            if (r == "apps/mine") { RequireMethod(m, "GET"); HandleAppsMine(ctx); return; }
            if (r == "apps/register") { RequireMethod(m, "POST"); HandleAppRegister(ctx); return; }
            if (r == "apps/update") { RequireMethod(m, "POST"); HandleAppUpdate(ctx); return; }
            if (r == "apps/delete") { RequireMethod(m, "POST"); HandleAppDelete(ctx); return; }
            if (r == "apps/authorize") { RequireMethod(m, "POST"); HandleAppAuthorize(ctx); return; }
            if (r == "apps/revoke") { RequireMethod(m, "POST"); HandleAppRevoke(ctx); return; }
            if (r == "apps/scores") { RequireMethod(m, "GET"); HandleAppScores(ctx); return; }
            if (r == "apps/play") { RequireMethod(m, "POST"); HandleAppPlay(ctx); return; }
            if (r == "minigames") { RequireMethod(m, "GET"); HandleMiniGames(ctx); return; }
            if (r == "apps/score") { RequireMethod(m, "POST"); HandleAppScoreSubmit(ctx); return; }

            if (r == "push") { RequireMethod(m, "GET"); HandlePush(ctx); return; }
            if (r == "push/subscribe") { RequireMethod(m, "POST"); HandlePushSubscribe(ctx); return; }
            if (r == "push/unsubscribe") { RequireMethod(m, "POST"); HandlePushUnsubscribe(ctx); return; }
            if (r == "push/test") { RequireMethod(m, "POST"); HandlePushTest(ctx); return; }
            if (r == "push/pending") { RequireMethod(m, "GET"); HandlePushPending(ctx); return; }
            if (r == "gifts") { RequireMethod(m, "GET"); HandleGifts(ctx); return; }
            if (r == "gifts/sent") { RequireMethod(m, "GET"); HandleGiftsSent(ctx); return; }
            if (r == "gifts/send") { RequireMethod(m, "POST"); HandleGiftSend(ctx); return; }
            if (r == "gifts/seen") { RequireMethod(m, "POST"); HandleGiftSeen(ctx); return; }
            if (r == "gifts/delete") { RequireMethod(m, "POST"); HandleGiftDelete(ctx); return; }
            if (r == "games") { RequireMethod(m, "GET"); HandleGames(ctx); return; }
            if (r == "game") { RequireMethod(m, "GET"); HandleGame(ctx); return; }
            if (r == "game/upload") { RequireMethod(m, "POST"); HandleGameUpload(ctx); return; }
            if (r == "game/edit") { RequireMethod(m, "POST"); HandleGameEdit(ctx); return; }
            if (r == "game/cover") { RequireMethod(m, "POST"); HandleGameCover(ctx); return; }
            if (r == "game/delete") { RequireMethod(m, "POST"); HandleGameDelete(ctx); return; }
            if (r == "game/play") { RequireMethod(m, "POST"); HandleGamePlay(ctx); return; }
            if (r == "game/like") { RequireMethod(m, "POST"); HandleGameLike(ctx); return; }
            if (r == "friends") { RequireMethod(m, "GET"); HandleFriends(ctx); return; }
            if (r == "friend") { RequireMethod(m, "POST"); HandleFriendAction(ctx); return; }
            if (r == "messages/threads") { RequireMethod(m, "GET"); HandleThreads(ctx); return; }
            if (r == "stickers") { RequireMethod(m, "GET"); HandleStickers(ctx); return; }
            if (r == "stickers/pack") { RequireMethod(m, "POST"); HandleStickerPackCreate(ctx); return; }
            if (r == "stickers/pack/update") { RequireMethod(m, "POST"); HandleStickerPackUpdate(ctx); return; }
            if (r == "stickers/pack/delete") { RequireMethod(m, "POST"); HandleStickerPackDelete(ctx); return; }
            if (r == "stickers/add") { RequireMethod(m, "POST"); HandleStickerAdd(ctx); return; }
            if (r == "stickers/remove") { RequireMethod(m, "POST"); HandleStickerRemove(ctx); return; }
            if (r == "messages") { HandleMessages(ctx); return; }
            if (r == "messages/send") { RequireMethod(m, "POST"); HandleMessageSend(ctx); return; }
            if (r == "messages/schedule") { RequireMethod(m, "POST"); HandleMessageSchedule(ctx); return; }
            if (r == "messages/scheduled") { RequireMethod(m, "GET"); HandleScheduledList(ctx); return; }
            if (r == "messages/schedule/cancel") { RequireMethod(m, "POST"); HandleScheduledCancel(ctx); return; }
            if (r == "messages/schedule/now") { RequireMethod(m, "POST"); HandleScheduledNow(ctx); return; }
            if (r == "messages/read") { RequireMethod(m, "POST"); HandleMessageRead(ctx); return; }
            if (r == "messages/delete") { RequireMethod(m, "POST"); HandleMessageDelete(ctx); return; }
            if (r == "messages/wait") { RequireMethod(m, "GET"); HandleMessagesWait(ctx); return; }
            if (r == "messages/typing") { RequireMethod(m, "POST"); HandleMessageTyping(ctx); return; }
            if (r == "messages/react") { RequireMethod(m, "POST"); HandleMessageReact(ctx); return; }
            if (r == "messages/forward") { RequireMethod(m, "POST"); HandleMessageForward(ctx); return; }
            if (r == "messages/search") { RequireMethod(m, "GET"); HandleMessageSearch(ctx); return; }
            if (r == "messages/revoke") { RequireMethod(m, "POST"); HandleMessageRevoke(ctx); return; }
            if (r == "messages/pin") { RequireMethod(m, "POST"); HandleMessagePin(ctx); return; }
            if (r == "notifications") { RequireMethod(m, "GET"); HandleNotifications(ctx); return; }
            if (r == "notifications/read") { RequireMethod(m, "POST"); HandleNotificationsRead(ctx); return; }
            if (r == "notifications/wait") { RequireMethod(m, "GET"); HandleNotificationsWait(ctx); return; }
            if (r == "online") { RequireMethod(m, "GET"); HandleOnline(ctx); return; }
            if (r == "stats") { RequireMethod(m, "GET"); HandleStats(ctx); return; }
            if (r == "groups") { HandleGroups(ctx); return; }
            if (r == "group") { HandleGroup(ctx); return; }
            if (r == "group/create") { RequireMethod(m, "POST"); HandleGroupCreate(ctx); return; }
            if (r == "group/join") { RequireMethod(m, "POST"); HandleGroupJoin(ctx, true); return; }
            if (r == "group/leave") { RequireMethod(m, "POST"); HandleGroupJoin(ctx, false); return; }
            if (r == "group/feed") { RequireMethod(m, "GET"); HandleGroupFeed(ctx); return; }
            if (r == "group/edit") { RequireMethod(m, "POST"); HandleGroupEdit(ctx); return; }
            if (r == "group/avatar") { RequireMethod(m, "POST"); HandleGroupAvatar(ctx); return; }
            if (r == "group/kick") { RequireMethod(m, "POST"); HandleGroupKick(ctx); return; }
            if (r == "group/role") { RequireMethod(m, "POST"); HandleGroupRole(ctx); return; }
            if (r == "group/request") { RequireMethod(m, "POST"); HandleGroupRequest(ctx); return; }
            if (r == "group/requests") { RequireMethod(m, "GET"); HandleGroupRequests(ctx); return; }
            if (r == "group/answer") { RequireMethod(m, "POST"); HandleGroupAnswer(ctx); return; }
            if (r == "group/pending") { RequireMethod(m, "GET"); HandleGroupPending(ctx); return; }
            if (r == "group/review") { RequireMethod(m, "POST"); HandleGroupReview(ctx); return; }
            if (r == "albums") { RequireMethod(m, "GET"); HandleAlbums(ctx); return; }
            if (r == "album") { RequireMethod(m, "GET"); HandleAlbum(ctx); return; }
            if (r == "album/save") { RequireMethod(m, "POST"); HandleAlbumSave(ctx); return; }
            if (r == "album/delete") { RequireMethod(m, "POST"); HandleAlbumDelete(ctx); return; }
            if (r == "album/assign") { RequireMethod(m, "POST"); HandleAlbumAssign(ctx); return; }
            if (r == "album/unfiled") { RequireMethod(m, "GET"); HandleAlbumUnfiled(ctx); return; }
            if (r == "stories") { RequireMethod(m, "GET"); HandleStories(ctx); return; }
            if (r == "story") { RequireMethod(m, "GET"); HandleStory(ctx); return; }
            if (r == "story/viewers") { RequireMethod(m, "GET"); HandleStoryViewers(ctx); return; }
            if (r == "story/add") { RequireMethod(m, "POST"); HandleStoryAdd(ctx); return; }
            if (r == "story/seen") { RequireMethod(m, "POST"); HandleStorySeen(ctx); return; }
            if (r == "story/delete") { RequireMethod(m, "POST"); HandleStoryDelete(ctx); return; }
            if (r == "tag") { RequireMethod(m, "GET"); HandleTag(ctx); return; }
            if (r == "tags") { RequireMethod(m, "GET"); HandleTags(ctx); return; }
            if (r == "report") { RequireMethod(m, "POST"); HandleReport(ctx); return; }

            if (r == "transfer") { RequireMethod(m, "GET"); HandleTransferGet(ctx); return; }
            if (r == "transfers") { RequireMethod(m, "GET"); HandleTransferList(ctx); return; }
            if (r == "transfer/start") { RequireMethod(m, "POST"); HandleTransferStart(ctx); return; }
            if (r == "transfer/claim") { RequireMethod(m, "POST"); HandleTransferClaim(ctx); return; }
            if (r == "transfer/accept") { RequireMethod(m, "POST"); HandleTransferAccept(ctx); return; }
            if (r == "transfer/decline") { RequireMethod(m, "POST"); HandleTransferDecline(ctx); return; }
            if (r == "transfer/cancel") { RequireMethod(m, "POST"); HandleTransferCancel(ctx); return; }
            if (r == "transfer/chunk") { if (IsMethod(ctx.Req, "GET")) HandleTransferChunkGet(ctx); else HandleTransferChunkPut(ctx); return; }
            if (r == "transfer/finish") { RequireMethod(m, "POST"); HandleTransferFinish(ctx); return; }

            if (r.StartsWith("admin/", StringComparison.Ordinal)) { DispatchAdmin(ctx, r.Substring(6)); return; }

            throw new ApiException(404, "unknown-endpoint", "Unknown endpoint");
        }

        // ============================================================ helpers

        private static bool IsMethod(HttpRequest req, params string[] methods)
        {
            for (int i = 0; i < methods.Length; i++)
                if (string.Equals(req.Method, methods[i], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void RequireMethod(string actual, string expected)
        {
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new ApiException(405, "method", expected + " only");
        }

        private void VerifySigned(HttpRequest req, byte[] key, string scope, string ip)
        {
            string ts = req.Header("X-Api-Ts");
            string nonce = req.Header("X-Api-Nonce");
            string sig = req.Header("X-Api-Sig");
            if (string.IsNullOrEmpty(ts) || string.IsNullOrEmpty(nonce) || string.IsNullOrEmpty(sig))
                throw new ApiException(401, "unsigned", "Signed request required");
            if (!Crypto.IsFreshTimestamp(ts, DateTime.UtcNow))
                throw new ApiException(401, "stale", "Clock skew or stale request");
            if (!Crypto.IsValidNonce(nonce))
                throw new ApiException(401, "bad-nonce", "Malformed nonce");

            string expected = Crypto.Signature(key, req.Method, req.CanonicalTarget(), ts, nonce, req.Body);
            if (!Crypto.FixedEquals(expected, sig))
                throw new ApiException(401, "bad-signature", "Bad signature");

            if (!_preAuthNonces.TryUse(scope + ":" + nonce))
                throw new ApiException(401, "replay", "Replayed request");
        }

        private Dictionary<string, object> DecryptBody(HttpRequest req, byte[] key)
        {
            if (req.Body == null || req.Body.Length == 0) return new Dictionary<string, object>();
            if (!_cfg.EncryptApi) return Json.ParseObject(req.BodyText(), _cfg.MaxJsonDepth);
            byte[] plain = Crypto.Open(key, req.BodyText());
            if (plain == null) throw new ApiException(400, "bad-envelope", "Cannot decrypt request body");
            return Json.ParseObject(Encoding.UTF8.GetString(plain), _cfg.MaxJsonDepth);
        }

        private Dictionary<string, object> ReadBody(HttpRequest req, byte[] key, bool encrypted)
        {
            if (req.Body == null || req.Body.Length == 0) return new Dictionary<string, object>();
            string text;
            if (encrypted)
            {
                byte[] plain = Crypto.Open(key, req.BodyText());
                if (plain == null) throw new ApiException(400, "bad-envelope", "Cannot decrypt request body");
                text = Encoding.UTF8.GetString(plain);
            }
            else text = req.BodyText();
            return Json.ParseObject(text, _cfg.MaxJsonDepth);
        }

        private void SetSessionCookie(HttpRequest req, HttpResponse resp, Session session)
        {
            int maxAge = _cfg.SessionHours * 3600;
            resp.SetCookie(_cfg.CookieName, session.Id, _cfg.CookiePath(), maxAge,
                           _web.CookieSecure(req), true, "Lax");
        }

        private void ClearSessionCookie(HttpRequest req, HttpResponse resp)
        {
            resp.SetCookie(_cfg.CookieName, "", _cfg.CookiePath(), 0,
                           _web.CookieSecure(req), true, "Lax");
        }

        private static string UaHash(HttpRequest req)
        {
            string ua = req.Header("User-Agent") ?? "";
            return Crypto.Hex(Crypto.Sha256(Encoding.UTF8.GetBytes(ua))).Substring(0, 16);
        }

        private void SendSealedKey(HttpRequest req, HttpResponse resp, byte[] key, int status, string json)
        {
            byte[] plain = Encoding.UTF8.GetBytes(json ?? "");
            if (_cfg.EncryptApi && key != null)
            {
                string envelope = Crypto.Seal(key, plain);
                resp.Status = status;
                resp.ContentType = "text/plain; charset=utf-8";
                resp.Body = Encoding.UTF8.GetBytes(envelope);
                resp.Set("X-Api-Enc", "1");
                resp.Set("Cache-Control", "no-store");
                _web.ApplySecurityHeaders(resp, req);
            }
            else
            {
                _web.SendJson(req, resp, status, json);
            }
        }

        private void SendSealed(ApiCtx ctx, int status, string json)
        {
            SendSealedKey(ctx.Req, ctx.Resp, ctx.Session == null ? null : ctx.Session.Key, status, json);
        }

        private void SendOk(ApiCtx ctx, JsonBuilder body)
        {
            body.Prop("ok", true);
            body.EndObject();
            SendSealed(ctx, 200, body.ToString());
        }

        private void SendError(ApiCtx ctx, int status, string code, string message)
        {
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("ok", false);
            b.Prop("error", code);
            b.Prop("message", message);
            b.EndObject();
            SendSealed(ctx, status, b.ToString());
        }

        private void FailPlain(HttpResponse resp, int status, string code, string message, int retryAfter)
        {
            JsonBuilder b = new JsonBuilder(256);
            b.BeginObject();
            b.Prop("ok", false);
            b.Prop("error", code);
            b.Prop("message", message);
            if (retryAfter > 0) b.Prop("retryAfter", retryAfter);
            b.EndObject();
            resp.Status = status;
            resp.ContentType = "application/json; charset=utf-8";
            resp.Body = Encoding.UTF8.GetBytes(b.ToString());
            resp.Set("Cache-Control", "no-store");
            if (retryAfter > 0) resp.Set("Retry-After", retryAfter.ToString(CultureInfo.InvariantCulture));
        }

        private bool Allow(long userId, string action, int limit, int windowSec)
        {
            if (limit <= 0) return true;
            string key = userId.ToString(CultureInfo.InvariantCulture) + ":" + action;
            DateTime now = DateTime.UtcNow;
            lock (_actionLock)
            {
                ActionWindow w;
                if (!_actions.TryGetValue(key, out w) || (now - w.StartUtc).TotalSeconds >= windowSec)
                {
                    w = new ActionWindow();
                    w.StartUtc = now;
                    w.Count = 0;
                    _actions[key] = w;
                }
                w.Count++;
                if (_actions.Count > 5000 && w.Count == 1) PruneActionsLocked(now);
                return w.Count <= limit;
            }
        }

        private void PruneActionsLocked(DateTime now)
        {
            List<string> dead = new List<string>();
            foreach (KeyValuePair<string, ActionWindow> kv in _actions)
                if ((now - kv.Value.StartUtc).TotalSeconds > 3600) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) _actions.Remove(dead[i]);
        }

        private bool AllowRegister(string ip)
        {
            int limit = _cfg.RegistrationsPerHour;
            if (limit <= 0) return true;
            DateTime now = DateTime.UtcNow;
            lock (_actionLock)
            {
                ActionWindow w;
                if (!_registerRate.TryGetValue(ip, out w) || (now - w.StartUtc).TotalHours >= 1)
                {
                    w = new ActionWindow();
                    w.StartUtc = now;
                    w.Count = 0;
                    _registerRate[ip] = w;
                }
                w.Count++;
                return w.Count <= limit;
            }
        }

        private bool AllowFeedback(string ip)
        {
            int limit = _cfg.FeedbackPerHour;
            if (limit <= 0) return true;
            DateTime now = DateTime.UtcNow;
            lock (_actionLock)
            {
                ActionWindow w;
                if (!_feedbackRate.TryGetValue(ip, out w) || (now - w.StartUtc).TotalHours >= 1)
                {
                    w = new ActionWindow();
                    w.StartUtc = now;
                    w.Count = 0;
                    _feedbackRate[ip] = w;
                }
                w.Count++;
                return w.Count <= limit;
            }
        }

        private void RequireAdmin(User u)
        {
            if (u == null || u.Role != "admin") throw new ApiException(403, "forbidden", "Administrator rights required");
        }

        private void RequireModerator(User u)
        {
            if (u == null || (u.Role != "admin" && u.Role != "moderator"))
                throw new ApiException(403, "forbidden", "Moderator rights required");
        }

        /// <summary>
        /// One granular right, e.g. <c>Perms.Reports</c>. Administrators always pass;
        /// a moderator passes only when the set includes the flag (or when the set is
        /// empty, which is the old "full moderator" default).
        /// </summary>
        private void RequirePermission(User u, string flag)
        {
            if (Perms.Has(u, flag)) return;
            throw new ApiException(403, "forbidden", "You do not have the \"" + flag + "\" permission");
        }

        /// <summary>Passes when the account holds at least one of the flags.</summary>
        private void RequireAnyPermission(User u, params string[] flags)
        {
            for (int i = 0; i < flags.Length; i++) if (Perms.Has(u, flags[i])) return;
            throw new ApiException(403, "forbidden", "You do not have the rights for that");
        }

        private int LimitParam(ApiCtx ctx, int def, int max)
        {
            int v = 0;
            string s = ctx.Query == null ? null : GetQuery(ctx.Query, "limit");
            if (!string.IsNullOrEmpty(s)) int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
            if (v <= 0) v = def;
            return Math.Min(v, max);
        }

        private long LongQuery(ApiCtx ctx, string key)
        {
            string s = ctx.Query == null ? null : GetQuery(ctx.Query, key);
            long v;
            if (!string.IsNullOrEmpty(s) && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return 0;
        }

        private static string GetQuery(Dictionary<string, string> q, string key)
        {
            string v;
            return q != null && q.TryGetValue(key, out v) ? v : null;
        }

        private static string BodyStr(ApiCtx ctx, string key, string def)
        {
            return Json.GetString(ctx.Body, key, def);
        }

        private static long BodyLong(ApiCtx ctx, string key, long def)
        {
            return Json.GetLong(ctx.Body, key, def);
        }

        private static bool BodyBool(ApiCtx ctx, string key, bool def)
        {
            return Json.GetBool(ctx.Body, key, def);
        }
    }
}

