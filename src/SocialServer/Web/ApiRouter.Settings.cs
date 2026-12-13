using System;
using System.Collections.Generic;
using System.Globalization;
using Social.Core;

namespace Social.Web
{
    public sealed partial class ApiRouter
    {
        // ========================================================== settings

        private void HandleAdminSettings(ApiCtx ctx)
        {
            if (!IsMethod(ctx.Req, "GET")) { RequireMethod(ctx.Req.Method, "GET"); }

            JsonBuilder b = new JsonBuilder(4096);
            b.BeginObject();

            b.Name("site").BeginObject()
                .Prop("name", _cfg.SiteName)
                .Prop("shortName", _cfg.SiteShort)
                .Prop("tagline", _cfg.SiteTagline)
                .Prop("description", _cfg.SiteDescription)
                .Prop("baseUrl", _cfg.BaseUrl)
                .Prop("motd", _cfg.Motd)
                .Prop("footer", _cfg.Footer)
                .Prop("supportEmail", _cfg.SupportEmail)
                .Prop("defaultLanguage", _cfg.DefaultLanguage)
                .Prop("defaultTheme", _cfg.DefaultTheme)
                .Prop("registration", _cfg.Registration)
                .Prop("inviteOnly", _cfg.InviteOnly)
                .Prop("inviteCode", _cfg.InviteCode)
                .Prop("accountsPerIp", _cfg.AccountsPerIp)
                .Prop("guestMode", _cfg.GuestMode)
                .Prop("guestPassword", _cfg.GuestPassword)
                .Prop("kioskMode", _cfg.KioskMode)
                .Prop("kioskIdleSec", _cfg.KioskIdleSec)
                .Prop("firstUserAdmin", _cfg.FirstUserAdmin)
                .Prop("defaultSound", _cfg.DefaultSound)
                .Prop("allowAccountDelete", _cfg.AllowAccountDelete)
                .EndObject();

            b.Name("security").BeginObject()
                .Prop("requireCaptcha", _cfg.RequireCaptcha)
                .Prop("encryptApi", _cfg.EncryptApi)
                .Prop("adminPrivateOnly", _cfg.AdminPrivateOnly)
                .Prop("hsts", _cfg.Hsts)
                .Prop("externalMedia", _cfg.ExternalMedia)
                .Prop("allowRoleChange", _cfg.AllowRoleChange)
                .Prop("allowSelfDemote", _cfg.AllowSelfDemote)
                .Prop("allowSelfDelete", _cfg.AllowSelfDelete)
                .Prop("protectLastAdmin", _cfg.ProtectLastAdmin)
                .Prop("sessionHours", _cfg.SessionHours)
                .Prop("maxFailedLoginsPerIp", _cfg.MaxFailedLoginsPerIp)
                .Prop("loginLockSeconds", _cfg.LoginLockSeconds)
                .EndObject();

            b.Name("limits").BeginObject()
                .Prop("requestsPerMinute", _cfg.RequestsPerMinute)
                .Prop("registrationsPerHour", _cfg.RegistrationsPerHour)
                .Prop("postsPer10Min", _cfg.PostsPer10Min)
                .Prop("commentsPer10Min", _cfg.CommentsPer10Min)
                .Prop("messagesPerMin", _cfg.MessagesPerMin)
                .Prop("likesPerMin", _cfg.LikesPerMin)
                .Prop("searchPerMin", _cfg.SearchPerMin)
                .Prop("reportsPerHour", _cfg.ReportsPerHour)
                .Prop("maxNameLength", _cfg.MaxNameLength)
                .Prop("maxStatusLength", _cfg.MaxStatusLength)
                .Prop("maxBioLength", _cfg.MaxBioLength)
                .Prop("maxUsernameLength", _cfg.MaxUsernameLength)
                .Prop("maxPostLength", _cfg.MaxPostLength)
                .Prop("maxCommentLength", _cfg.MaxCommentLength)
                .Prop("maxMessageLength", _cfg.MaxMessageLength)
                .Prop("maxMessageImageKB", _cfg.MaxMessageImageKB)
                .Prop("maxVoiceKB", _cfg.MaxVoiceKB)
                .Prop("maxVoiceSec", _cfg.MaxVoiceSec)
                .Prop("maxFileKB", _cfg.MaxFileKB)
                .Prop("messageRevokeMin", _cfg.MessageRevokeMin)
                .Prop("maxAudioKB", _cfg.MaxAudioKB)
                .Prop("maxVideoKB", _cfg.MaxVideoKB)
                .Prop("maxAudioFiles", _cfg.MaxAudioFiles)
                .Prop("maxVideoFiles", _cfg.MaxVideoFiles)
                .Prop("feedbackPerHour", _cfg.FeedbackPerHour)
                .Prop("maxCallMembers", _cfg.MaxCallMembers)
                .Prop("callStun", _cfg.CallStun)
                .Prop("callTurn", _cfg.CallTurn)
                .Prop("callTurnUser", _cfg.CallTurnUser)
                .Prop("callIcePolicy", _cfg.CallIcePolicy)
                .Prop("giftPerHour", _cfg.GiftPerHour)
                .Prop("maxGiftMessage", _cfg.MaxGiftMessage)
                .Prop("maxGameKB", _cfg.MaxGameKB)
                .Prop("maxGameFiles", _cfg.MaxGameFiles)
                .Prop("storyHours", _cfg.StoryHours)
                .Prop("maxStoryKB", _cfg.MaxStoryKB)
                .Prop("maxStoryVideoKB", _cfg.MaxStoryVideoKB)
                .Prop("storyPerDay", _cfg.StoryPerDay)
                .Prop("maxStoryCaption", _cfg.MaxStoryCaption)
                .Prop("maxMessageVideoKB", _cfg.MaxMessageVideoKB)
                .Prop("maxTransferMB", _cfg.MaxTransferMB)                .Prop("transferChunkKB", _cfg.TransferChunkKB)
                .Prop("transferTtlMin", _cfg.TransferTtlMin)
                .Prop("pushEnabled", _cfg.PushEnabled)
                .Prop("pushSubject", _cfg.PushSubject)
                .Prop("pushTtlSec", _cfg.PushTtlSec)
                .Prop("pushMaxPerUser", _cfg.PushMaxPerUser)
                .Prop("appsEnabled", _cfg.AppsEnabled)
                .Prop("appStorageKeys", _cfg.AppStorageKeys)
                .Prop("appValueBytes", _cfg.AppValueBytes)
                .Prop("maxAvatarKB", _cfg.MaxAvatarKB)
                .Prop("maxPostImageKB", _cfg.MaxPostImageKB)
                .Prop("editWindowMin", _cfg.EditWindowMin)
                .Prop("postEditHistory", _cfg.PostEditHistory)
                .Prop("postEditsKeep", _cfg.PostEditsKeep)
                .EndObject();

            b.Name("server").BeginObject()
                .Prop("port", _cfg.Port)
                .Prop("bind", _cfg.Bind)
                .Prop("adminPort", _cfg.AdminPort)
                .Prop("adminBind", _cfg.AdminBind)
                .Prop("adminEnabled", _cfg.AdminEnabled)
                .Prop("publicBasePath", _cfg.PublicBasePath)
                .Prop("cookieSecure", _cfg.CookieSecure)
                .EndObject();

            b.Name("ui").BeginObject()
                .Prop("refreshMs", _cfg.RefreshMs)
                .Prop("onlineWindowSec", _cfg.OnlineWindowSec)
                .Prop("allowThemes", _cfg.AllowThemes)
                .Prop("allowSounds", _cfg.AllowSounds)
                .Prop("liveNotifications", _cfg.LiveNotifications)
                .Prop("notifyWaitSec", _cfg.NotifyWaitSec)
                .Prop("giftsEnabled", _cfg.GiftsEnabled)
                .Prop("gamesEnabled", _cfg.GamesEnabled)
                .Prop("gamesReady", RufflePresent())
                .Prop("miniGames", _cfg.MiniGames)
                .Prop("storiesEnabled", _cfg.StoriesEnabled)
                .Prop("stickersEnabled", _cfg.StickersEnabled)
                .Prop("customStickers", _cfg.CustomStickers)
                .Prop("stickersVipOnly", _cfg.StickersVipOnly)
                .Prop("stickerPacksPerUser", _cfg.StickerPacksPerUser)
                .Prop("stickersPerPack", _cfg.StickersPerPack)
                .Prop("maxStickerKB", _cfg.MaxStickerKB)
                .Prop("scheduleMaxPerUser", _cfg.ScheduleMaxPerUser)
                .Prop("scheduleMaxDays", _cfg.ScheduleMaxDays)
                .Prop("scheduleTickSec", _cfg.ScheduleTickSec)
                .Prop("skin", _cfg.Skin)
                .Prop("skinLocked", _cfg.SkinLocked)
                .Prop("skinSchedule", _cfg.SkinSchedule)
                .Prop("effectsEnabled", _cfg.EffectsEnabled)
                .Prop("font", _cfg.Font)
                .Prop("soundPack", _cfg.SoundPack)
                .Prop("storageCleanupDays", _cfg.StorageCleanupDays)
                .Prop("storageCleanupMax", _cfg.StorageCleanupMax)
                .EndObject();

            b.Name("logging").BeginObject()
                .Prop("level", _cfg.LogLevel.ToString())
                .Prop("apiTrace", _cfg.ApiTrace)
                .Prop("maxFileMB", _cfg.LogMaxFileMB)
                .Prop("retentionDays", _cfg.LogRetentionDays)
                .EndObject();

            b.Name("storage").BeginObject()
                .Prop("backupIntervalMin", _cfg.BackupIntervalMin)
                .Prop("backupKeep", _cfg.BackupKeep)
                .Prop("saveDebounceMs", _cfg.SaveDebounceMs)
                .Prop("readOnlyOnError", _cfg.ReadOnlyOnError)
                .EndObject();

            b.Prop("configPath", _cfg.ConfigPath);
            b.Prop("note", "Port, bind, web root and data dir need a restart.");
            SendOk(ctx, b);
        }

        private void HandleAdminSettingsSave(ApiCtx ctx)
        {
            Dictionary<string, object> site = Json.Get(ctx.Body, "site") as Dictionary<string, object>;
            Dictionary<string, object> security = Json.Get(ctx.Body, "security") as Dictionary<string, object>;
            Dictionary<string, object> limits = Json.Get(ctx.Body, "limits") as Dictionary<string, object>;
            Dictionary<string, object> ui = Json.Get(ctx.Body, "ui") as Dictionary<string, object>;
            Dictionary<string, object> logging = Json.Get(ctx.Body, "logging") as Dictionary<string, object>;
            Dictionary<string, object> storage = Json.Get(ctx.Body, "storage") as Dictionary<string, object>;
            Dictionary<string, object> server = Json.Get(ctx.Body, "server") as Dictionary<string, object>;

            List<string> warnings = new List<string>();

            // ------------------------------------------------------------- site
            if (site != null)
            {
                if (site.ContainsKey("name"))
                {
                    string name = Util.SingleLine(Json.GetString(site, "name", _cfg.SiteName), 60);
                    if (name.Length == 0) throw new ApiException(400, "bad-name", "Site name cannot be empty");
                    _cfg.SiteName = name;
                    _cfg.SetIniValue("site", "name", name);
                }
                if (site.ContainsKey("shortName"))
                {
                    string shortName = Util.SingleLine(Json.GetString(site, "shortName", _cfg.SiteShort), 3);
                    if (shortName.Length == 0) shortName = "S";
                    _cfg.SiteShort = shortName;
                    _cfg.SetIniValue("site", "shortName", shortName);
                }
                if (site.ContainsKey("tagline"))
                {
                    _cfg.SiteTagline = Util.SingleLine(Json.GetString(site, "tagline", ""), 120);
                    _cfg.SetIniValue("site", "tagline", _cfg.SiteTagline);
                }
                if (site.ContainsKey("description"))
                {
                    _cfg.SiteDescription = Util.SingleLine(Json.GetString(site, "description", ""), 300);
                    _cfg.SetIniValue("site", "description", _cfg.SiteDescription);
                }
                if (site.ContainsKey("baseUrl"))
                {
                    string url = Json.GetString(site, "baseUrl", "").Trim();
                    if (url.Length > 0 && !Util.IsHttpUrl(url))
                        throw new ApiException(400, "bad-base-url", "baseUrl must start with http:// or https://");
                    _cfg.BaseUrl = url;
                    _cfg.SetIniValue("site", "baseUrl", url);
                }
                if (site.ContainsKey("motd"))
                {
                    _cfg.Motd = Util.CleanText(Json.GetString(site, "motd", ""), 500);
                    _cfg.SetIniValue("site", "motd", _cfg.Motd);
                }
                if (site.ContainsKey("footer"))
                {
                    _cfg.Footer = Util.SingleLine(Json.GetString(site, "footer", ""), 200);
                    _cfg.SetIniValue("site", "footer", _cfg.Footer);
                }
                if (site.ContainsKey("supportEmail"))
                {
                    string email = Json.GetString(site, "supportEmail", "").Trim();
                    if (email.Length > 0 && !Util.IsValidEmail(email))
                        throw new ApiException(400, "bad-email", "Bad support email");
                    _cfg.SupportEmail = email;
                    _cfg.SetIniValue("site", "supportEmail", email);
                }
                if (site.ContainsKey("defaultLanguage"))
                {
                    string lang = Json.GetString(site, "defaultLanguage", "").Trim().ToLowerInvariant();
                    if (lang != "ru" && lang != "en" && lang != "uk" && lang != "lt")
                        throw new ApiException(400, "bad-lang", "Unknown language");
                    _cfg.DefaultLanguage = lang;
                    _cfg.SetIniValue("site", "defaultLanguage", lang);
                }
                if (site.ContainsKey("defaultTheme"))
                {
                    string theme = Json.GetString(site, "defaultTheme", "").Trim().ToLowerInvariant();
                    if (theme != "light" && theme != "dark" && theme != "oled")
                        throw new ApiException(400, "bad-theme", "Unknown theme");
                    _cfg.DefaultTheme = theme;
                    _cfg.SetIniValue("site", "defaultTheme", theme);
                }
                if (site.ContainsKey("registration"))
                {
                    _cfg.Registration = Json.GetBool(site, "registration", _cfg.Registration);
                    _cfg.SetIniValue("site", "registration", _cfg.Registration ? "true" : "false");
                }
                if (site.ContainsKey("inviteOnly"))
                {
                    _cfg.InviteOnly = Json.GetBool(site, "inviteOnly", _cfg.InviteOnly);
                    _cfg.SetIniValue("site", "inviteOnly", _cfg.InviteOnly ? "true" : "false");
                }
                if (site.ContainsKey("inviteCode"))
                {
                    // a code with whitespace in it is a support ticket waiting to
                    // happen, and it is compared verbatim
                    _cfg.InviteCode = Util.SingleLine(Json.GetString(site, "inviteCode", _cfg.InviteCode), 64).Trim();
                    _cfg.SetIniValue("site", "inviteCode", _cfg.InviteCode);
                }
                if (site.ContainsKey("accountsPerIp"))
                {
                    int perIp = Json.GetInt(site, "accountsPerIp", _cfg.AccountsPerIp);
                    if (perIp < 0) perIp = 0;
                    if (perIp > 100) perIp = 100;
                    _cfg.AccountsPerIp = perIp;
                    _cfg.SetIniValue("site", "accountsPerIp", perIp.ToString(CultureInfo.InvariantCulture));
                }
                if (site.ContainsKey("firstUserAdmin"))
                {
                    _cfg.FirstUserAdmin = Json.GetBool(site, "firstUserAdmin", _cfg.FirstUserAdmin);
                    _cfg.SetIniValue("site", "firstUserAdmin", _cfg.FirstUserAdmin ? "true" : "false");
                }
                if (site.ContainsKey("defaultSound"))
                {
                    _cfg.DefaultSound = Json.GetBool(site, "defaultSound", _cfg.DefaultSound);
                    _cfg.SetIniValue("site", "defaultSound", _cfg.DefaultSound ? "true" : "false");
                }
                if (site.ContainsKey("allowAccountDelete"))
                {
                    _cfg.AllowAccountDelete = Json.GetBool(site, "allowAccountDelete", _cfg.AllowAccountDelete);
                    _cfg.SetIniValue("site", "allowAccountDelete", _cfg.AllowAccountDelete ? "true" : "false");
                }
                if (site.ContainsKey("guestMode"))
                {
                    _cfg.GuestMode = Json.GetBool(site, "guestMode", _cfg.GuestMode);
                    _cfg.SetIniValue("site", "guestMode", _cfg.GuestMode ? "true" : "false");
                }
                if (site.ContainsKey("guestPassword"))
                {
                    _cfg.GuestPassword = Util.SingleLine(Json.GetString(site, "guestPassword", ""), 80);
                    _cfg.SetIniValue("site", "guestPassword", _cfg.GuestPassword);
                }
                if (site.ContainsKey("kioskMode"))
                {
                    _cfg.KioskMode = Json.GetBool(site, "kioskMode", _cfg.KioskMode);
                    _cfg.SetIniValue("site", "kioskMode", _cfg.KioskMode ? "true" : "false");
                }
                if (site.ContainsKey("kioskIdleSec"))
                {
                    int idle = Json.GetInt(site, "kioskIdleSec", _cfg.KioskIdleSec);
                    if (idle < 15) idle = 15;
                    if (idle > 3600) idle = 3600;
                    _cfg.KioskIdleSec = idle;
                    _cfg.SetIniValue("site", "kioskIdleSec", idle.ToString(CultureInfo.InvariantCulture));
                }
            }

            // --------------------------------------------------------- security
            if (security != null)
            {
                if (security.ContainsKey("requireCaptcha"))
                {
                    _cfg.RequireCaptcha = Json.GetBool(security, "requireCaptcha", _cfg.RequireCaptcha);
                    _cfg.SetIniValue("security", "requireCaptcha", _cfg.RequireCaptcha ? "true" : "false");
                }
                if (security.ContainsKey("encryptApi"))
                {
                    _cfg.EncryptApi = Json.GetBool(security, "encryptApi", _cfg.EncryptApi);
                    _cfg.SetIniValue("security", "encryptApi", _cfg.EncryptApi ? "true" : "false");
                    warnings.Add("encryptApi changes take effect for new requests immediately");
                }
                if (security.ContainsKey("adminPrivateOnly"))
                {
                    _cfg.AdminPrivateOnly = Json.GetBool(security, "adminPrivateOnly", _cfg.AdminPrivateOnly);
                    _cfg.SetIniValue("security", "adminPrivateOnly", _cfg.AdminPrivateOnly ? "true" : "false");
                }
                if (security.ContainsKey("hsts"))
                {
                    _cfg.Hsts = Json.GetBool(security, "hsts", _cfg.Hsts);
                    _cfg.SetIniValue("security", "hsts", _cfg.Hsts ? "true" : "false");
                }
                if (security.ContainsKey("externalMedia"))
                {
                    _cfg.ExternalMedia = Json.GetBool(security, "externalMedia", _cfg.ExternalMedia);
                    _cfg.SetIniValue("security", "externalMedia", _cfg.ExternalMedia ? "true" : "false");
                }
                if (security.ContainsKey("allowRoleChange"))
                {
                    _cfg.AllowRoleChange = Json.GetBool(security, "allowRoleChange", _cfg.AllowRoleChange);
                    _cfg.SetIniValue("security", "allowRoleChange", _cfg.AllowRoleChange ? "true" : "false");
                }
                if (security.ContainsKey("allowSelfDemote"))
                {
                    _cfg.AllowSelfDemote = Json.GetBool(security, "allowSelfDemote", _cfg.AllowSelfDemote);
                    _cfg.SetIniValue("security", "allowSelfDemote", _cfg.AllowSelfDemote ? "true" : "false");
                }
                if (security.ContainsKey("allowSelfDelete"))
                {
                    _cfg.AllowSelfDelete = Json.GetBool(security, "allowSelfDelete", _cfg.AllowSelfDelete);
                    _cfg.SetIniValue("security", "allowSelfDelete", _cfg.AllowSelfDelete ? "true" : "false");
                }
                if (security.ContainsKey("protectLastAdmin"))
                {
                    _cfg.ProtectLastAdmin = Json.GetBool(security, "protectLastAdmin", _cfg.ProtectLastAdmin);
                    _cfg.SetIniValue("security", "protectLastAdmin", _cfg.ProtectLastAdmin ? "true" : "false");
                }
                if (security.ContainsKey("sessionHours"))
                {
                    int hours = Json.GetInt(security, "sessionHours", _cfg.SessionHours);
                    if (hours < 1 || hours > 8760) throw new ApiException(400, "bad-session", "Session hours must be 1..8760");
                    _cfg.SessionHours = hours;
                    _cfg.SetIniValue("server", "sessionHours", hours.ToString(CultureInfo.InvariantCulture));
                }
                if (security.ContainsKey("maxFailedLoginsPerIp"))
                {
                    int v = Json.GetInt(security, "maxFailedLoginsPerIp", _cfg.MaxFailedLoginsPerIp);
                    if (v < 3) v = 3;
                    _cfg.MaxFailedLoginsPerIp = v;
                    _cfg.SetIniValue("security", "maxFailedLoginsPerIp", v.ToString(CultureInfo.InvariantCulture));
                }
                if (security.ContainsKey("loginLockSeconds"))
                {
                    int v = Json.GetInt(security, "loginLockSeconds", _cfg.LoginLockSeconds);
                    if (v < 10) v = 10;
                    _cfg.LoginLockSeconds = v;
                    _cfg.SetIniValue("security", "loginLockSeconds", v.ToString(CultureInfo.InvariantCulture));
                }
            }

            // ----------------------------------------------------------- limits
            if (limits != null)
            {
                ApplyLimit(limits, "requestsPerMinute", _cfg.RequestsPerMinute, 10, delegate(int v) { _cfg.RequestsPerMinute = v; });
                ApplyLimit(limits, "registrationsPerHour", _cfg.RegistrationsPerHour, 1, delegate(int v) { _cfg.RegistrationsPerHour = v; });
                ApplyLimit(limits, "postsPer10Min", _cfg.PostsPer10Min, 1, delegate(int v) { _cfg.PostsPer10Min = v; });
                ApplyLimit(limits, "commentsPer10Min", _cfg.CommentsPer10Min, 1, delegate(int v) { _cfg.CommentsPer10Min = v; });
                ApplyLimit(limits, "likesPerMin", _cfg.LikesPerMin, 1, delegate(int v) { _cfg.LikesPerMin = v; });
                ApplyLimit(limits, "searchPerMin", _cfg.SearchPerMin, 1, delegate(int v) { _cfg.SearchPerMin = v; });
                ApplyLimit(limits, "reportsPerHour", _cfg.ReportsPerHour, 1, delegate(int v) { _cfg.ReportsPerHour = v; });
                ApplyLimit(limits, "maxNameLength", _cfg.MaxNameLength, 4, delegate(int v) { _cfg.MaxNameLength = v; });
                ApplyLimit(limits, "maxStatusLength", _cfg.MaxStatusLength, 10, delegate(int v) { _cfg.MaxStatusLength = v; });
                ApplyLimit(limits, "maxBioLength", _cfg.MaxBioLength, 0, delegate(int v) { _cfg.MaxBioLength = v; });
                ApplyLimit(limits, "maxUsernameLength", _cfg.MaxUsernameLength, 4, delegate(int v) { _cfg.MaxUsernameLength = v; });
                ApplyLimit(limits, "messagesPerMin", _cfg.MessagesPerMin, 1, delegate(int v) { _cfg.MessagesPerMin = v; });
                ApplyLimit(limits, "maxPostLength", _cfg.MaxPostLength, 200, delegate(int v) { _cfg.MaxPostLength = v; });
                ApplyLimit(limits, "maxCommentLength", _cfg.MaxCommentLength, 100, delegate(int v) { _cfg.MaxCommentLength = v; });
                ApplyLimit(limits, "maxMessageLength", _cfg.MaxMessageLength, 100, delegate(int v) { _cfg.MaxMessageLength = v; });
                ApplyLimit(limits, "maxMessageImageKB", _cfg.MaxMessageImageKB, 64, delegate(int v) { _cfg.MaxMessageImageKB = v; });
                ApplyLimit(limits, "maxVoiceKB", _cfg.MaxVoiceKB, 64, delegate(int v) { _cfg.MaxVoiceKB = v; });
                ApplyLimit(limits, "maxVoiceSec", _cfg.MaxVoiceSec, 5, delegate(int v) { _cfg.MaxVoiceSec = v; });
                ApplyLimit(limits, "maxFileKB", _cfg.MaxFileKB, 64, delegate(int v) { _cfg.MaxFileKB = v; });
                ApplyLimit(limits, "messageRevokeMin", _cfg.MessageRevokeMin, 0, delegate(int v) { _cfg.MessageRevokeMin = v; });
                ApplyLimit(limits, "maxAudioKB", _cfg.MaxAudioKB, 256, delegate(int v) { _cfg.MaxAudioKB = v; });
                ApplyLimit(limits, "maxVideoKB", _cfg.MaxVideoKB, 256, delegate(int v) { _cfg.MaxVideoKB = v; });
                ApplyLimit(limits, "maxAudioFiles", _cfg.MaxAudioFiles, 1, delegate(int v) { _cfg.MaxAudioFiles = v; });
                ApplyLimit(limits, "maxVideoFiles", _cfg.MaxVideoFiles, 1, delegate(int v) { _cfg.MaxVideoFiles = v; });
                ApplyLimit(limits, "feedbackPerHour", _cfg.FeedbackPerHour, 1, delegate(int v) { _cfg.FeedbackPerHour = v; });
                ApplyLimit(limits, "maxCallMembers", _cfg.MaxCallMembers, 2, delegate(int v) { _cfg.MaxCallMembers = v; });
                ApplyLimit(limits, "giftPerHour", _cfg.GiftPerHour, 0, delegate(int v) { _cfg.GiftPerHour = v; });
                ApplyLimit(limits, "maxGiftMessage", _cfg.MaxGiftMessage, 0, delegate(int v) { _cfg.MaxGiftMessage = v; });
                ApplyLimit(limits, "maxGameKB", _cfg.MaxGameKB, 64, delegate(int v) { _cfg.MaxGameKB = v; });
                ApplyLimit(limits, "maxGameFiles", _cfg.MaxGameFiles, 0, delegate(int v) { _cfg.MaxGameFiles = v; });
                ApplyLimit(limits, "storyHours", _cfg.StoryHours, 1, delegate(int v) { _cfg.StoryHours = v; });
                ApplyLimit(limits, "maxStoryKB", _cfg.MaxStoryKB, 64, delegate(int v) { _cfg.MaxStoryKB = v; });
                ApplyLimit(limits, "maxStoryVideoKB", _cfg.MaxStoryVideoKB, 64, delegate(int v) { _cfg.MaxStoryVideoKB = v; });
                ApplyLimit(limits, "storyPerDay", _cfg.StoryPerDay, 0, delegate(int v) { _cfg.StoryPerDay = v; });
                ApplyLimit(limits, "maxStoryCaption", _cfg.MaxStoryCaption, 0, delegate(int v) { _cfg.MaxStoryCaption = v; });
                ApplyLimit(limits, "maxMessageVideoKB", _cfg.MaxMessageVideoKB, 64, delegate(int v) { _cfg.MaxMessageVideoKB = v; });
                if (limits.ContainsKey("appsEnabled"))
                {
                    _cfg.AppsEnabled = Json.GetBool(limits, "appsEnabled", _cfg.AppsEnabled);
                    _cfg.SetIniValue("apps", "enabled", _cfg.AppsEnabled ? "true" : "false");
                }
                ApplyLimit(limits, "appStorageKeys", _cfg.AppStorageKeys, 1, delegate(int v) { _cfg.AppStorageKeys = v; });
                ApplyLimit(limits, "appValueBytes", _cfg.AppValueBytes, 64, delegate(int v) { _cfg.AppValueBytes = v; });
                if (limits.ContainsKey("pushEnabled"))
                {
                    _cfg.PushEnabled = Json.GetBool(limits, "pushEnabled", _cfg.PushEnabled);
                    _cfg.SetIniValue("push", "enabled", _cfg.PushEnabled ? "true" : "false");
                }
                if (limits.ContainsKey("pushSubject"))
                {
                    _cfg.PushSubject = Util.SingleLine(Json.GetString(limits, "pushSubject", ""), 200);
                    _cfg.SetIniValue("push", "subject", _cfg.PushSubject);
                }
                ApplyLimit(limits, "pushTtlSec", _cfg.PushTtlSec, 60, delegate(int v) { _cfg.PushTtlSec = v; });
                ApplyLimit(limits, "pushMaxPerUser", _cfg.PushMaxPerUser, 1, delegate(int v) { _cfg.PushMaxPerUser = v; });
                ApplyLimit(limits, "maxTransferMB", _cfg.MaxTransferMB, 1, delegate(int v) { _cfg.MaxTransferMB = v; });
                ApplyLimit(limits, "transferChunkKB", _cfg.TransferChunkKB, 32, delegate(int v) { _cfg.TransferChunkKB = v; });
                ApplyLimit(limits, "transferTtlMin", _cfg.TransferTtlMin, 1, delegate(int v) { _cfg.TransferTtlMin = v; });
                if (limits.ContainsKey("callStun"))
                {
                    _cfg.CallStun = Util.SingleLine(Json.GetString(limits, "callStun", _cfg.CallStun), 400);
                    _cfg.SetIniValue("limits", "callStun", _cfg.CallStun);
                }
                if (limits.ContainsKey("callTurn"))
                {
                    _cfg.CallTurn = Util.SingleLine(Json.GetString(limits, "callTurn", _cfg.CallTurn), 400);
                    _cfg.SetIniValue("limits", "callTurn", _cfg.CallTurn);
                }
                if (limits.ContainsKey("callTurnUser"))
                {
                    _cfg.CallTurnUser = Util.SingleLine(Json.GetString(limits, "callTurnUser", _cfg.CallTurnUser), 120);
                    _cfg.SetIniValue("limits", "callTurnUser", _cfg.CallTurnUser);
                }
                if (limits.ContainsKey("callTurnPass"))
                {
                    _cfg.CallTurnPass = Util.SingleLine(Json.GetString(limits, "callTurnPass", _cfg.CallTurnPass), 120);
                    _cfg.SetIniValue("limits", "callTurnPass", _cfg.CallTurnPass);
                }
                if (limits.ContainsKey("callIcePolicy"))
                {
                    string policy = Json.GetString(limits, "callIcePolicy", _cfg.CallIcePolicy).Trim().ToLowerInvariant();
                    if (policy != "relay") policy = "all";
                    _cfg.CallIcePolicy = policy;
                    _cfg.SetIniValue("limits", "callIcePolicy", policy);
                }
                ApplyLimit(limits, "maxAvatarKB", _cfg.MaxAvatarKB, 16, delegate(int v) { _cfg.MaxAvatarKB = v; });
                ApplyLimit(limits, "maxPostImageKB", _cfg.MaxPostImageKB, 64, delegate(int v) { _cfg.MaxPostImageKB = v; });
                ApplyLimit(limits, "editWindowMin", _cfg.EditWindowMin, 0, delegate(int v) { _cfg.EditWindowMin = v; });
                if (limits.ContainsKey("postEditsKeep"))
                {
                    // capped on purpose: a hundred thousand revisions of one post is
                    // a way to fill the disk through a form field
                    int v = Json.GetInt(limits, "postEditsKeep", _cfg.PostEditsKeep);
                    if (v < 0) v = 0;
                    if (v > 200) v = 200;
                    _cfg.PostEditsKeep = v;
                    _cfg.SetIniValue("limits", "postEditsKeep", v.ToString(CultureInfo.InvariantCulture));
                }
                if (limits.ContainsKey("postEditHistory"))
                {
                    _cfg.PostEditHistory = Json.GetBool(limits, "postEditHistory", _cfg.PostEditHistory);
                    _cfg.SetIniValue("limits", "postEditHistory", _cfg.PostEditHistory ? "true" : "false");
                }
            }

            // --------------------------------------------------------------- ui
            if (ui != null)
            {
                if (ui.ContainsKey("refreshMs"))
                {
                    int v = Json.GetInt(ui, "refreshMs", _cfg.RefreshMs);
                    if (v < 1000) v = 1000;
                    if (v > 60000) v = 60000;
                    _cfg.RefreshMs = v;
                    _cfg.SetIniValue("ui", "refreshMs", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("onlineWindowSec"))
                {
                    int v = Json.GetInt(ui, "onlineWindowSec", _cfg.OnlineWindowSec);
                    if (v < 30) v = 30;
                    _cfg.OnlineWindowSec = v;
                    _cfg.SetIniValue("ui", "onlineWindowSec", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("allowThemes"))
                {
                    _cfg.AllowThemes = Util.SingleLine(Json.GetString(ui, "allowThemes", _cfg.AllowThemes), 60);
                    _cfg.SetIniValue("ui", "allowThemes", _cfg.AllowThemes);
                }
                if (ui.ContainsKey("allowSounds"))
                {
                    _cfg.AllowSounds = Json.GetBool(ui, "allowSounds", _cfg.AllowSounds);
                    _cfg.SetIniValue("ui", "allowSounds", _cfg.AllowSounds ? "true" : "false");
                }
                if (ui.ContainsKey("liveNotifications"))
                {
                    _cfg.LiveNotifications = Json.GetBool(ui, "liveNotifications", _cfg.LiveNotifications);
                    _cfg.SetIniValue("ui", "liveNotifications", _cfg.LiveNotifications ? "true" : "false");
                }
                if (ui.ContainsKey("notifyWaitSec"))
                {
                    int v = Json.GetInt(ui, "notifyWaitSec", _cfg.NotifyWaitSec);
                    if (v < 1) v = 1;
                    if (v > 25) v = 25;
                    _cfg.NotifyWaitSec = v;
                    _cfg.SetIniValue("ui", "notifyWaitSec", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("giftsEnabled"))
                {
                    _cfg.GiftsEnabled = Json.GetBool(ui, "giftsEnabled", _cfg.GiftsEnabled);
                    _cfg.SetIniValue("ui", "giftsEnabled", _cfg.GiftsEnabled ? "true" : "false");
                }
                if (ui.ContainsKey("gamesEnabled"))
                {
                    _cfg.GamesEnabled = Json.GetBool(ui, "gamesEnabled", _cfg.GamesEnabled);
                    _cfg.SetIniValue("ui", "gamesEnabled", _cfg.GamesEnabled ? "true" : "false");
                }
                if (ui.ContainsKey("miniGames"))
                {
                    _cfg.MiniGames = Json.GetBool(ui, "miniGames", _cfg.MiniGames);
                    _cfg.SetIniValue("ui", "miniGames", _cfg.MiniGames ? "true" : "false");
                }
                if (ui.ContainsKey("stickersEnabled"))
                {
                    _cfg.StickersEnabled = Json.GetBool(ui, "stickersEnabled", _cfg.StickersEnabled);
                    _cfg.SetIniValue("ui", "stickersEnabled", _cfg.StickersEnabled ? "true" : "false");
                }
                if (ui.ContainsKey("customStickers"))
                {
                    _cfg.CustomStickers = Json.GetBool(ui, "customStickers", _cfg.CustomStickers);
                    _cfg.SetIniValue("ui", "customStickers", _cfg.CustomStickers ? "true" : "false");
                }
                if (ui.ContainsKey("stickersVipOnly"))
                {
                    _cfg.StickersVipOnly = Json.GetBool(ui, "stickersVipOnly", _cfg.StickersVipOnly);
                    _cfg.SetIniValue("ui", "stickersVipOnly", _cfg.StickersVipOnly ? "true" : "false");
                }
                if (ui.ContainsKey("stickerPacksPerUser"))
                {
                    int v = Json.GetInt(ui, "stickerPacksPerUser", _cfg.StickerPacksPerUser);
                    if (v < 0) v = 0;
                    if (v > 100) v = 100;
                    _cfg.StickerPacksPerUser = v;
                    _cfg.SetIniValue("ui", "stickerPacksPerUser", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("stickersPerPack"))
                {
                    int v = Json.GetInt(ui, "stickersPerPack", _cfg.StickersPerPack);
                    if (v < 1) v = 1;
                    if (v > 300) v = 300;
                    _cfg.StickersPerPack = v;
                    _cfg.SetIniValue("ui", "stickersPerPack", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("maxStickerKB"))
                {
                    int v = Json.GetInt(ui, "maxStickerKB", _cfg.MaxStickerKB);
                    if (v < 16) v = 16;
                    if (v > 4096) v = 4096;
                    _cfg.MaxStickerKB = v;
                    _cfg.SetIniValue("ui", "maxStickerKB", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("scheduleMaxPerUser"))
                {
                    int v = Json.GetInt(ui, "scheduleMaxPerUser", _cfg.ScheduleMaxPerUser);
                    if (v < 1) v = 1;
                    if (v > 200) v = 200;
                    _cfg.ScheduleMaxPerUser = v;
                    _cfg.SetIniValue("ui", "scheduleMaxPerUser", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("scheduleMaxDays"))
                {
                    int v = Json.GetInt(ui, "scheduleMaxDays", _cfg.ScheduleMaxDays);
                    if (v < 1) v = 1;
                    if (v > 365) v = 365;
                    _cfg.ScheduleMaxDays = v;
                    _cfg.SetIniValue("ui", "scheduleMaxDays", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("scheduleTickSec"))
                {
                    int v = Json.GetInt(ui, "scheduleTickSec", _cfg.ScheduleTickSec);
                    if (v < 1) v = 1;
                    if (v > 600) v = 600;
                    _cfg.ScheduleTickSec = v;
                    _cfg.SetIniValue("ui", "scheduleTickSec", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("skin"))
                {
                    _cfg.Skin = Config.NormalizeSkin(Json.GetString(ui, "skin", _cfg.Skin));
                    _cfg.SetIniValue("ui", "skin", _cfg.Skin);
                }
                if (ui.ContainsKey("skinLocked"))
                {
                    _cfg.SkinLocked = Json.GetBool(ui, "skinLocked", _cfg.SkinLocked);
                    _cfg.SetIniValue("ui", "skinLocked", _cfg.SkinLocked ? "true" : "false");
                }
                if (ui.ContainsKey("skinSchedule"))
                {
                    // the value is parsed, never trusted: a bad range is stored but
                    // simply never matches, and Validate() warns about a broken one
                    _cfg.SkinSchedule = Util.SingleLine(Json.GetString(ui, "skinSchedule", ""), 400);
                    _cfg.SetIniValue("ui", "skinSchedule", _cfg.SkinSchedule);
                }
                if (ui.ContainsKey("effectsEnabled"))
                {
                    _cfg.EffectsEnabled = Json.GetBool(ui, "effectsEnabled", _cfg.EffectsEnabled);
                    _cfg.SetIniValue("ui", "effectsEnabled", _cfg.EffectsEnabled ? "true" : "false");
                }
                if (ui.ContainsKey("font"))
                {
                    _cfg.Font = Config.NormalizeFont(Json.GetString(ui, "font", _cfg.Font));
                    _cfg.SetIniValue("ui", "font", _cfg.Font);
                }
                if (ui.ContainsKey("soundPack"))
                {
                    _cfg.SoundPack = Config.NormalizePack(Json.GetString(ui, "soundPack", _cfg.SoundPack));
                    _cfg.SetIniValue("ui", "soundPack", _cfg.SoundPack);
                }
                if (ui.ContainsKey("storageCleanupDays"))
                {
                    int v = Json.GetInt(ui, "storageCleanupDays", _cfg.StorageCleanupDays);
                    if (v < 0) v = 0;
                    if (v > 3650) v = 3650;
                    _cfg.StorageCleanupDays = v;
                    _cfg.SetIniValue("ui", "storageCleanupDays", v.ToString(CultureInfo.InvariantCulture));
                }
                if (ui.ContainsKey("storageCleanupMax"))
                {
                    // the cap that stops one click from emptying a folder; the
                    // endpoint reads it again on every call, so a lower value
                    // takes effect without a restart
                    int v = Json.GetInt(ui, "storageCleanupMax", _cfg.StorageCleanupMax);
                    if (v < 1) v = 1;
                    if (v > 5000) v = 5000;
                    _cfg.StorageCleanupMax = v;
                    _cfg.SetIniValue("ui", "storageCleanupMax", v.ToString(CultureInfo.InvariantCulture));
                }
            }

            // ---------------------------------------------------------- logging
            if (logging != null)
            {
                if (logging.ContainsKey("level"))
                {
                    string level = Json.GetString(logging, "level", "Info").Trim().ToLowerInvariant();
                    LogLevel parsed = LogLevel.Info;
                    if (level == "error") parsed = LogLevel.Error;
                    else if (level == "warn") parsed = LogLevel.Warn;
                    else if (level == "info") parsed = LogLevel.Info;
                    else if (level == "debug") parsed = LogLevel.Debug;
                    else if (level == "verbose") parsed = LogLevel.Verbose;
                    else throw new ApiException(400, "bad-level", "Unknown log level");
                    _cfg.LogLevel = parsed;
                    _cfg.SetIniValue("logging", "level", parsed.ToString());
                    Log.Configure(_cfg);
                }
                if (logging.ContainsKey("apiTrace"))
                {
                    _cfg.ApiTrace = Json.GetBool(logging, "apiTrace", _cfg.ApiTrace);
                    _cfg.SetIniValue("logging", "apiTrace", _cfg.ApiTrace ? "true" : "false");
                    Log.Configure(_cfg);
                }
                if (logging.ContainsKey("maxFileMB"))
                {
                    int v = Json.GetInt(logging, "maxFileMB", _cfg.LogMaxFileMB);
                    if (v < 1) v = 1;
                    _cfg.LogMaxFileMB = v;
                    _cfg.SetIniValue("logging", "maxFileMB", v.ToString(CultureInfo.InvariantCulture));
                }
                if (logging.ContainsKey("retentionDays"))
                {
                    int v = Json.GetInt(logging, "retentionDays", _cfg.LogRetentionDays);
                    if (v < 0) v = 0;
                    _cfg.LogRetentionDays = v;
                    _cfg.SetIniValue("logging", "retentionDays", v.ToString(CultureInfo.InvariantCulture));
                }
            }

            // ---------------------------------------------------------- storage
            if (storage != null)
            {
                if (storage.ContainsKey("backupIntervalMin"))
                {
                    int v = Json.GetInt(storage, "backupIntervalMin", _cfg.BackupIntervalMin);
                    if (v < 0) v = 0;
                    _cfg.BackupIntervalMin = v;
                    _cfg.SetIniValue("storage", "backupIntervalMin", v.ToString(CultureInfo.InvariantCulture));
                }
                if (storage.ContainsKey("backupKeep"))
                {
                    int v = Json.GetInt(storage, "backupKeep", _cfg.BackupKeep);
                    if (v < 1) v = 1;
                    _cfg.BackupKeep = v;
                    _cfg.SetIniValue("storage", "backupKeep", v.ToString(CultureInfo.InvariantCulture));
                }
                if (storage.ContainsKey("saveDebounceMs"))
                {
                    int v = Json.GetInt(storage, "saveDebounceMs", _cfg.SaveDebounceMs);
                    if (v < 100) v = 100;
                    _cfg.SaveDebounceMs = v;
                    _cfg.SetIniValue("storage", "saveDebounceMs", v.ToString(CultureInfo.InvariantCulture));
                }
                if (storage.ContainsKey("readOnlyOnError"))
                {
                    _cfg.ReadOnlyOnError = Json.GetBool(storage, "readOnlyOnError", _cfg.ReadOnlyOnError);
                    _cfg.SetIniValue("storage", "readOnlyOnError", _cfg.ReadOnlyOnError ? "true" : "false");
                }
            }

            // ----------------------------------------------------------- server
            if (server != null)
            {
                if (server.ContainsKey("publicBasePath"))
                {
                    string p = Json.GetString(server, "publicBasePath", "").Trim();
                    if (p.Length > 0 && !p.StartsWith("/", StringComparison.Ordinal)) p = "/" + p;
                    if (p.EndsWith("/", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 1);
                    _cfg.PublicBasePath = p;
                    _cfg.SetIniValue("server", "publicBasePath", p);
                    warnings.Add("publicBasePath needs a restart");
                }
                if (server.ContainsKey("cookieSecure"))
                {
                    string v = Json.GetString(server, "cookieSecure", "auto").Trim().ToLowerInvariant();
                    if (v != "auto" && v != "true" && v != "false")
                        throw new ApiException(400, "bad-cookie", "cookieSecure must be auto, true or false");
                    _cfg.CookieSecure = v;
                    _cfg.SetIniValue("server", "cookieSecure", v);
                }
                if (server.ContainsKey("port") || server.ContainsKey("bind") ||
                    server.ContainsKey("adminPort") || server.ContainsKey("adminBind"))
                {
                    warnings.Add("port / bind / adminPort need a restart");
                }
            }

            Log.Info("ADMIN", "@" + ctx.User.Username + " updated site settings");

            JsonBuilder b = new JsonBuilder(512);
            b.BeginObject();
            b.Name("warnings").BeginArray();
            for (int i = 0; i < warnings.Count; i++) b.Str(warnings[i]);
            b.EndArray();
            SendOk(ctx, b);
        }

        private void ApplyLimit(Dictionary<string, object> src, string key, int current, int minimum, Action<int> setter)
        {
            if (!src.ContainsKey(key)) return;
            int v = Json.GetInt(src, key, current);
            if (v < minimum) v = minimum;
            setter(v);
            _cfg.SetIniValue("limits", key, v.ToString(CultureInfo.InvariantCulture));
        }
    }
}
