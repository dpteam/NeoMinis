# API reference

Base: `http(s)://host[:port]` (default public port `55150`, admin board `55160`),
optional `server.publicBasePath`.

Two kinds of endpoints:

* **pre-auth** — `handshake`, `health`, `register`, `login`, `recover`
* **session** — everything else under `/api/`

Responses are JSON. Session endpoints are **signed** and their bodies **sealed**
(see [SECURITY.md](SECURITY.md)); errors on the auth layer are plain JSON with
`{"ok":false,"error":"code","message":"..."}` and an appropriate status.

---

## Pre-auth

### `GET /api/handshake`

Public parameters needed before any crypto work.

```json
{
  "ok": true, "version": "1.0.0",
  "scheme": "hmac-sha256+ctr", "kdf": "pbkdf2-sha256", "kdfIterations": 12000,
  "serverTimeUnix": 1794155543, "encryptApi": true, "captchaRequired": true,
  "userCount": 8, "firstUserAdmin": true,
  "site": { "name": "Social", "shortName": "S", "tagline": "...", "registration": true,
            "inviteOnly": false, "adminBoard": false, "adminPort": 55160,
            "defaultLanguage": "ru", "defaultTheme": "light",
            "themes": ["light","dark","oled"], "languages": ["ru","en","uk","lt"],
            "maxPostLength": 8000, "maxAvatarKB": 512, "refreshMs": 5000, "...": "..." },
  "captcha": { "id": "…", "svg": "<svg…>", "ttl": 300 }
}
```

The captcha is a fresh single-use challenge; its answer never appears in the payload
(digits are drawn as seven-segment `<line>` paths, there is no `<text>` element).

### `GET /api/health`

```json
{ "ok": true, "status": "ok|degraded", "version": "1.0.0", "uptimeSec": 64,
  "users": 8, "online": 1, "storageReadOnly": false, "lastSave": "2026-11-08T…Z" }
```

`degraded` means storage writes are failing; reads still work.

### `POST /api/register`

Headers: `X-Auth-User`, `X-Auth-Verifier` (64 hex), `X-Auth-Salt` (32 hex),
`X-Api-Ts`, `X-Api-Nonce`, `X-Api-Sig`, `X-Api-Enc: 1`.
Body (sealed): `{ "displayName": "...", "captchaId": "...", "captcha": "1234", "invite": "" }`.

`200` → `{ ok, sessionSalt, recoveryCode, user, me, site }` and a `Set-Cookie` session.
Errors: `400 bad-username|bad-verifier|bad-salt|captcha`, `403 registration-closed|invite`,
`409 username-taken`, `429 locked|rate-limit`, `503 read-only`.

### `POST /api/login`

Same headers, body may be empty. `200` → same shape as register (without
`recoveryCode`). Errors: `401 bad-credentials`, `403 banned`, `429 locked`.

### `POST /api/recover`

Headers: `X-Auth-User`, `X-Auth-Recover` (recovery code), `X-Auth-Salt`, plus the
usual signature headers signed with a key derived from the recovery code.
Body: `{ "newVerifier": "…64 hex…" }`.
`200` → `{ ok, recoveryCode }` (a **new** code; the old one is dead, all sessions dropped).

---

## Session endpoints

Common requirements: cookie `sid`, headers `X-Api-Ts`, `X-Api-Nonce`, `X-Api-Sig`,
`X-Api-Enc: 1`, sealed body for `POST`. All bodies below are the **plaintext**
inside the envelope.

Status codes used throughout: `400` validation, `401` auth/signature, `403`
permission, `404` missing, `409` conflict, `413` too large, `429` rate limit,
`503` read-only storage.

### Account

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/me` | — | `{ me, site, notifications[5], threads[5] }` |
| POST | `/api/logout` | — | drops the session |
| GET | `/api/settings` | — | `{ user, site }` |
| POST | `/api/settings` | `theme`, `lang`, `sound`, `hideOnline`, `privacy`, `privacyPrefs`, `status`, `notifyMute[]` | `{ user }` |
| POST | `/api/password` | `oldVerifier`, `newVerifier` | `{ sessionSalt }` (all other sessions dropped) |
| POST | `/api/account/delete` | `verifier` (current password) | `{ deleted, records, files }` — irreversible |
| POST | `/api/avatar` | `data` (data URL, png/jpg/gif/webp) | `{ avatar }` |
| POST | `/api/profile/cover` | `data` (data URL, empty clears) | `{ cover }` |

`privacy` is the old coarse profile visibility (`public` / `friends` / `private`).`privacyPrefs` is the per-area switch set and takes an object:

```json
{ "write": "friends", "call": "nobody", "wall": "all",
  "gifts": "friends", "albums": "friends", "friends": "all" }
```

Each value is `all` (any signed-in account), `friends` or `nobody`; anything else
falls back to `all`, and a missing scope is `all` too — which is why an account
created before this feature keeps behaving exactly as before. The server stores only
the non-default pairs as one flat string (`write=friends,call=nobody`), so there is
no schema to migrate. `UserView` returns `privacyPrefs` to the owner and to staff
only.

Where each scope is enforced: `write` in `CanMessageUser`, `call` in
`CanCallUser` (`/api/call/start`), `wall` in `CanPostOnWall`, `gifts` in
`/api/gifts/send` and `canSend`, `albums` in `/api/albums` and `/api/album`,
`friends` in `/api/friends`. The owner and moderators always pass; a block always
wins over a permissive setting.

### Deleting your own account

`POST /api/account/delete` with the current password's verifier is the only way for a
person to erase themselves, and it is the real thing: `HardDeleteUser` removes the
posts, comments, messages, notifications, friendships, gifts, albums, stories and
sticker packs, and every media file those records owned is deleted from disk
(`MediaFilesOf` collects the list *before* the records are gone — that ordering is the
whole trick). The session dies with the account and the username becomes free again.

It is gated three ways: `site.allowAccountDelete` (an operator can switch the button
off entirely), the password itself (an open session on a shared computer must not be
enough), and `protectLastAdmin` — the last administrator cannot erase themselves out of
the site. Guests have no account to delete and get `403 guest`.

### Peer file transfer (friends only)

Files move browser to browser. The server is a relay: it holds the chunks in
memory while the transfer is alive and drops them the moment it ends, so nothing
is written to `data/media`, nothing survives a restart, and the EXE/APK blocklist
that protects ordinary attachments does not apply here.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/transfers` | — | `{ transfers[], offers }` (newest first, max 20) |
| GET | `/api/transfer` | `id` | `{ transfer }` |
| POST | `/api/transfer/start` | `to`, `name`, `size`, `sha256` | `{ transfer }` with an 8-digit `code` |
| POST | `/api/transfer/claim` | `code` | `{ transfer }` (state `claimed`) |
| POST | `/api/transfer/accept` | `id` | `{ transfer }` with `chunkSize` and `chunkCount` |
| POST | `/api/transfer/decline` | `id` | `{ transfer }` (state `declined`) |
| POST | `/api/transfer/cancel` | `id` | `{ transfer }` (either side may) |
| POST | `/api/transfer/chunk` | `id`, `index`, `data` (base64) | `{ received, chunkCount }` |
| GET | `/api/transfer/chunk` | `id`, `index` | `{ index, data }` |
| POST | `/api/transfer/finish` | `id`, `ok`, `error` | `{ transfer }` |

The flow is deliberately paranoid about consent:

1. **Friends only.** `start` refuses a stranger with `403 not-friend`, so the
   code alone never reaches somebody who is not on your list.
2. **A code pairs the two sides.** The sender reads it out; the receiver types
   it into `claim`. Only the addressed receiver can claim, and only while the
   offer is open. The code is returned to the sender only — the receiver's
   `transfer.code` is empty.
3. **Nothing moves before `accept`.** Until then `chunk` refuses with `400`, so a
   refused or ignored offer transfers exactly zero bytes.
4. **The receiver verifies.** `sha256` is what the sender announced; the client
   compares it with what it assembled and reports the outcome through `finish`.
   Either way the payload is dropped at that moment.
5. **Bounded.** `limits.maxTransferMB` (32) caps the file, `transferChunkKB`
   (256) the chunk, `transferTtlMin` (30) how long an offer stays claimable.
   Setting `maxTransferMB=0` switches the whole feature off (`403 transfers-off`).

States: `offered` → `claimed` → `active` → `done`, or `declined` / `cancelled` /
`expired`. Everything lives in `Core/Transfers.cs` and is swept on every call.

### Guest / kiosk (read-only)

| Method | Path | Headers | Result |
| --- | --- | --- | --- |
| POST | `/api/guest` | `X-Auth-Guest` (verifier), `X-Auth-Salt` | `{ sessionSalt, guest: true, me, site }` |

`X-Auth-Guest` is `PBKDF2(guestPassword, "social.login.v1|__guest__", N, 32)` — the
normal verifier recipe with the fixed pseudo-username `__guest__`. The server
derives the same value from `[site] guestPassword` and refuses a mismatch with
`bad-guest-password`; when no password is configured any verifier is accepted, and
in kiosk mode the password is ignored entirely so a terminal cannot lock itself out.

The resulting session is a real signed and sealed session with `UserId = 0`; the
router swaps in a throwaway viewer and answers `403 guest-readonly` for everything
that is not a `GET` on this whitelist: `me`, `feed`, `wall`, `post`, `comments`,
`likes`, `profile`, `people`, `search`, `search/posts`, `search/all`, `photos`,
`tag`, `tags`, `media`, `playlists`, `playlist`, `games`, `game`, `gifts`,
`friends`, `groups`, `group`, `group/feed`, `albums`, `album`, `stories`, `story`,
`stats`, `online`. Because the viewer has id 0 every existing visibility rule treats
it as a stranger: private profiles, friends-only walls and closed communities stay
hidden, `canMessage`/`canCall` are false, and the feed's `home` tab silently becomes
`global`. `/api/me` returns `{ me: { guest: true, kiosk } }`.

`handshake.site` carries `guestMode`, `kioskMode`, `guestPasswordRequired` and
`kioskIdleSec` so the SPA knows whether to auto-enter, ask for a password, or hide
the login form.

### Feed and posts

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/feed` | `tab=home|global|friends`, `before`, `since`, `limit` | `{ tab, posts[], hasMore, next }` or, with `since`, `{ tab, posts[], newCount, latest }` |
| GET | `/api/wall` | `user`, `before`, `limit` | `{ user, posts[], hasMore, next, canPost }` |
| GET | `/api/post` | `id` | `{ post, comments[] }` |
| POST | `/api/post` | `body`, `image`, `video`, `poll`, `scheduledFor`, `visibility`, `wall`, `group` | `{ post }` |
| POST | `/api/post/delete` | `id` | `{ ok }` |
| POST | `/api/post/edit` | `id`, `body`, `video`, `visibility`, `imageAction` (`keep|remove|replace`), `image` | `{ post }` or, when nothing changed, `{ post, unchanged: true }` |
| GET | `/api/post/edits` | `id` | `{ post, count, revisions[{ current?, body, image, video, visibility, created, editor }], kept }` |
| POST | `/api/post/pin` | `id`, `on` | `{ pinned }` |
| POST | `/api/post/repost` | `id`, `body`, `visibility` | `{ post }` |
| POST | `/api/like` | `id` | `{ liked, likes }` |
| GET | `/api/comments` | `post`, `before`, `limit` | `{ comments[], hasMore, next }` |
| POST | `/api/comment` | `post`, `body` | `{ comment, comments }` |
| POST | `/api/comment/delete` | `id` | `{ ok }` |
| GET | `/api/bookmarks` | `before`, `limit` | `{ posts[], hasMore, next, total }` |
| POST | `/api/bookmark` | `id` | `{ bookmarked, total }` || GET | `/api/likes` | `post`, `limit` | `{ users[], total }` |
| POST | `/api/poll` | `post`, `option` | `{ post }` (with the fresh poll state) |
| POST | `/api/reaction` | `id`, `emoji` | `{ post }` |
| GET | `/api/photos` | `user`, `before`, `limit` | `{ user, photos[{ id, image, created, likes, comments }], hasMore, next }` |

`visibility`: `public` (default) · `friends` · `private`.
`wall`: post to someone else's wall (friends only). `group`: post into a group you
belong to (wins over `wall`). `video`: an `http(s)` link; YouTube links get a
thumbnail card, `.mp4`/`.webm`/`.ogv` files play inline, everything else becomes a
link card.

**`since` is the "is anything new?" check.** Pass the id of the newest post already
on screen and the answer is only what came after it — `{ posts[], newCount, latest }`,
capped at 20. The client polls it every 25 s and shows a pill instead of rearranging
the list; a feed that moves under the reader is worse than a stale one. Both the paged
feed and the `since` check go through one filter in `SocialStore.FeedCore`, so the pill
can never count posts the list would hide.

Notifications: `POST /api/notifications/read` accepts `{ id }`, `{ all: true }`, or
`{ ids: [1,2,3] }`. The batch form exists because one grouped row on the page stands
for several notifications, and a single click should not become ten round trips.

Bookmarks are per user and private: `POST /api/bookmark` toggles the saved state
of a post and the reply tells you the new state and the total saved count.

`POST /api/post/edit` is limited to the author and the staff. When
`limits.editWindowMin` is greater than zero, an ordinary user can only edit a post
inside that window (moderators are never limited). Editing sets `post.edited`.

**Edit history.** With `limits.postEditHistory` on (the default), every edit that
actually changes something stores the *version being replaced* — not the new one — so
the live post is always current and nothing is rewritten on each change. A save with
no changes is a complete no-op: no revision, no counter bump, no `edited` stamp, and
the reply says `unchanged: true`.

`GET /api/post/edits` returns the live version first (`current: true`) followed by the
stored revisions, newest first. Only the **author and the staff** may read it:
`post.edits` (the count) is public, the old text is not — otherwise fixing a typo would
leave your first draft readable forever. `post.canSeeEdits` tells the client which of
the two it is looking at, so the mark is only a button when the server would answer.

Revisions keep their picture. When a post's image is replaced or removed, the old file
is **not** deleted while a revision still points at it, and the storage audit counts
those files as referenced rather than as orphans. `limits.postEditsKeep` caps the
revisions per post (0 = keep all, clamped to 200 in the admin panel so a form field
cannot fill the disk); the counter `post.edits` is separate and never shrinks, so
"edited 40 times" does not become "edited 20" when the oldest revision falls off.
Deleting a post deletes its history with it.

`poll` in `/api/post` is `{ question, options[] }`: 2–6 options, 80 chars each,
160 for the question. A poll alone is a valid post. Votes are single choice and
private-safe: `POST /api/poll` with `post` and `option` sets or changes the vote,
clicking the same option again withdraws it (`myVote` becomes `-1`). Every post
with a poll carries `poll: { question, total, myVote, options[{ text, votes, percent, mine }] }`.

`POST /api/post/pin` pins a post to the top of a wall or group feed; the post
author, the wall owner, the group owner and the staff may pin. Only one post per
wall/group stays pinned. `canEdit` / `canPin` come back with every post so the SPA
can render the buttons without guessing.

`POST /api/post/repost` shares a post onto your own wall with an optional comment
(`body`) and its own `visibility`. The copy carries `repostOf` — a compact snapshot
of the original (`id`, `body`, `image`, `video`, `created`, `likes`, `comments`,
`reposts`, `deleted`) plus `repostAuthor` — and the original's `reposts` counter goes
up by one. Reposting a repost points at the first original, so the counter never
double-counts. Deleting a repost takes one off the counter; if the original is gone
the card says so instead of breaking. The author gets a `repost` notification.

### Profiles, people, search

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/profile` | `user` or `username` | `{ user, posts[], friends[], groups[], photos[], canPost }` |
| POST | `/api/profile` | `displayName`, `bio`, `city`, `country`, `birthday`, `gender`, `website`, `email`, `status`, `favGames`, `favMovies`, `favMusic`, `favBooks`, `mood` | `{ user }` |
| GET | `/api/people` | `q`, `offset`, `limit` | `{ users[], total, offset, hasMore }` |
| GET | `/api/search` | `q` (≥ 2 chars) | `{ users[], posts[] }` |
| GET | `/api/search/posts` | `q`, `author`, `tag`, `media`, `since`, `until`, `sort`, `limit` | `{ posts[], hasMore, next, total, sort }` |

`birthday` must be `YYYY-MM-DD`; `gender` is `m` / `f` / `other` / empty.
`mood` is `happy` / `sad` / `neutral` / empty. The four `fav*` fields are free text
(≤ 200 chars) and, like the rest of the private block, are only returned when the
viewer is the owner, staff, a friend, or the profile is public.

`user.rating` is the old-VK vanity number, computed on the fly by
`Core/ProfileScore.cs` and never stored:

```json
{ "percent": 40, "badges": 7, "missing": ["avatar", "bio", "status"] }
```

`percent` is the weighted fill of fourteen fields (avatar 15, cover 5, bio 10,
status 10, birthday 10, city 5, country 5, gender 5, website 5, each of the four
`fav*` 5, a first post 10 — they add up to exactly 100). `badges` is a separate
achievement counter, because the two numbers answer different questions. `missing`
is the to-do list and is returned to the owner and staff only; everybody else sees
just the percent.

`/api/search/posts` is the filtered post search: `q` matches the body, `author` is
an id or a username, `tag` a hashtag without the `#`, `media` is
`image` / `video` / `poll` / `text`, `since` / `until` are dates and `sort` is
`recent` (default), `old` or `popular` (likes × 3 + comments). Only posts the
caller may see are returned, and an entirely empty filter set is rejected with
`400 empty-search` so a stray request cannot dump the whole network.

### Achievements

`site.badges` (handshake) lists the catalogue: `{ id, icon, manual }`. Badges live
on the user as a comma separated string (`user.badges`), the same format DeadVK
used, so imported profiles keep theirs. Auto badges are granted by the server as
soon as the counter is reached; manual ones only by an administrator.

| Id | Icon | Rule |
| --- | --- | --- |
| `first_post` | `pen-nib` | 1 post |
| `author` | `feather` | 10 posts |
| `writer` | `book-open` | 100 posts |
| `commenter` | `comment-dots` | 10 comments |
| `liker` | `heart-circle-plus` | 50 likes given |
| `lover` | `heart` | 10 likes received |
| `social` | `user-group` | 5 friends |
| `popular` | `fire` | 25 friends |
| `collector` | `bookmark` | 10 bookmarks |
| `chatter` | `comments` | 100 messages sent |
| `veteran` | `clock-rotate-left` | account older than 365 days |
| `verified` | `circle-check` | manual |
| `admin_grant` | `user-shield` | manual |

`GET /api/admin/user?id=` returns `badges`; `POST /api/admin/user` with
`action=badge`, `badge=<id>`, `on=true|false` grants or revokes one.
`POST /api/admin/badges/recalc` walks every account and grants whatever has been
earned (useful after an import or a rule change).

### Friends

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/friends` | `user` (optional) | `{ user, friends[], total, incoming[], outgoing[] }` |
| POST | `/api/friend` | `user`, `action` | `{ status, user }` |

`action`: `request` · `accept` · `decline` · `remove` · `block` · `unblock`.
`status` mirrors the resulting state: `pending`, `accepted`, `declined`, `removed`,
`blocked`, `unblocked`, `already`, `self`, `notfound`.

### Messages

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/messages/threads` | — | `{ threads[], unread }` || GET | `/api/messages` | `with`, `before`, `limit` | `{ other, messages[], hasMore, next }` || POST | `/api/messages/send` | `to`, `body`, `image`, `images[]`, `video`, `audio`, `audioSec`, `file`, `fileName`, `sticker`, `replyTo` | `{ message }` |
| GET | `/api/messages/wait` | `with`, `after`, `timeout` | `{ messages[], latest, typing, read, unread, live }` |
| POST | `/api/messages/typing` | `to` | `{ ok }` |
| POST | `/api/messages/react` | `id`, `emoji` | `{ message }` |
| POST | `/api/messages/forward` | `id`, `to` | `{ message }` |
| GET | `/api/messages/search` | `q` (≥ 2 chars), `with` (optional), `limit` | `{ results[{ message, peer }], total }` |
| POST | `/api/messages/read` | `with` | `{ unread }` |
| POST | `/api/messages/delete` | `id` | `{ ok }` (per-side delete) |
| POST | `/api/messages/revoke` | `id` | `{ message }` — delete for everyone |
| POST | `/api/messages/pin` | `id`, `on` | `{ pinned }` |
| POST | `/api/messages/schedule` | `to`, `body`, `sendAt` (ISO), `replyTo` | `{ message }` — a row that waits for its hour |
| GET | `/api/messages/scheduled` | — | `{ scheduled[{ id, to, replyTo, body, created, sendAt }], max, maxDays }` |
| POST | `/api/messages/schedule/cancel` | `id` | `{ ok, id }` — the sender only |
| POST | `/api/messages/schedule/now` | `id` | `{ message }` — send it early |
| GET | `/api/stickers` | — | `{ enabled, customEnabled, vipOnly, canCreate, maxPacks, maxPerPack, maxKb, packs[{ id, name, mine, shared, stickers[{ id, url }] }] }` || POST | `/api/stickers/pack` | `name` | `{ id, name, mine, shared }` |
| POST | `/api/stickers/pack/update` | `id`, `name` or `shared` | `{ id, name, shared }` |
| POST | `/api/stickers/pack/delete` | `id` | `{ ok, removed }` (sticker files are deleted too) |
| POST | `/api/stickers/add` | `pack`, `image` (data URL) | `{ id, url }` |
| POST | `/api/stickers/remove` | `id` | `{ ok }` |
| GET | `/api/theme` | — | **public**: `{ skin, configured, active, locked, effects, schedule, skins[{id,effect}] }` |

**Paging a conversation.** `before` is an **exclusive upper bound on the id**, so the
cursor for "load older" is the *oldest* id currently on screen — not the newest. Using
the newest re-serves the page you are already looking at; the client did exactly that
and duplicated the visible messages until it was fixed. `next` in the reply is the
oldest id of the page returned, which is the value to pass back as `before`.

**Stickers.** A built-in sticker is an id like `faces/smile` and its picture ships with
the site, so a message costs a few bytes. An uploaded sticker is `u<pack>/<sticker>`
and its file lives under `data/media/stickers`. Both namespaces are checked by the
server on send: a built-in id must exist in the catalogue, an uploaded one must be in a
pack the sender owns or one that is shared. Rendering is deliberately laxer than
sending — a sticker that was already delivered must still show for the person who
received it, even if the pack is private or was deleted afterwards (in which case the
picture is simply gone and the bubble renders empty). `canCreate` in the catalogue tells
the client whether to offer the "+" tab at all; a non-VIP user gets `vipOnly: true` and
`canCreate: false`, and every write answers `403 vip-only`.

**Scheduled messages.** A waiting message is a row in `data/scheduled.json` — text, an
optional `replyTo`, and `sendAt` — and nothing else happens until its hour. The send is
done by the supervisor loop (`ui.scheduleTickSec`, default 30 seconds), which hands each
due row to the same code `POST /api/messages/send` uses, so the recipient gets the usual
notification, unread counter and long-poll wake-up. Rows that came due while the server
was down are delivered on the first pass after a restart; they are not dropped. Text and
a quote only: an attachment would have to keep its file alive until then and collect it
when the row is cancelled, which is a different feature.

`sendAt` has to be in the future and within `ui.scheduleMaxDays` (default 30, max 365),
the body goes through the same length limit as a normal message, and one account may
hold at most `ui.scheduleMaxPerUser` rows (default 20, max 200) — `400 schedule-past`,
`400 schedule-far`, `400 schedule-full`. Recipient privacy, blocks and chat mutes are
checked at schedule time *and* again at delivery, because a block can happen in between;
a row that can no longer be delivered is dropped and the sender gets a `system`
notification saying why. `GET /api/messages?with=` also carries `scheduled[]` for that
conversation, which is what the strip above the composer paints from without an extra
request. Cancelling answers `404 no-schedule` for anyone but the sender, so the table
leaks no ids.

**Templates (skins).** `site.skins` in the handshake lists the fifteen template ids and
`site.skin` is the template in force right now (a holiday range from
`ui.skinSchedule` wins over the configured default). `POST /api/settings` with
`{ "skin": "paper" }` stores a choice on the account (`user.skin`), `{ "skin": "" }`
makes it follow the site default, and `{ "effect": "vhs" }` picks the atmosphere layer
independently. An id is written into a DOM attribute, so the server validates both
against known values and answers `400 bad-skin` / `400 bad-effect` otherwise — a value
like `"><script>` can never reach the page. The lists must stay in sync with `SKINS`
and `EFFECTS` in `public/assets/js/ui.js`; the C# side is the gate.

**`GET /api/theme` is public and unauthenticated** on purpose. It exists so a
launcher, a kiosk, a widget or a deployment script can ask "what does this instance
look like today" without a session — which is how a holiday theme gets applied without
a client release. It returns template ids and the schedule, never user data. `active`
is non-empty only while a scheduled range is in force, so that is the field to check.

```json
{ "ok": true, "skin": "horror", "configured": "branded", "active": "horror",
  "locked": false, "effects": true, "schedule": "horror:10-25:11-02",
  "skins": [ { "id": "branded", "effect": "none" }, { "id": "horror", "effect": "vhs" } ] }
```

`ui.skinLocked=true` turns `POST /api/settings` into a staff-only call (`403
skin-locked` for a regular account), for a deployment that wants one consistent look.

**Stickers** are files that ship with the site, not uploads. A message carries only
an id (`faces/smile`), so it costs a few bytes and writes nothing to `data/media`.
The server normalises the id against its own catalogue and refuses anything it does
not know — a client cannot point a message at an arbitrary path. `ui.stickersEnabled`
turns the picker off; the catalogue endpoint still answers, with `enabled: false`.

**Delete for me vs. delete for everyone.** `/api/messages/delete` hides the row on
one side only; the other person keeps their copy and the file stays until both
sides have dropped it. `/api/messages/revoke` is the other thing entirely: only the
author may call it, only within `limits.messageRevokeMin` minutes (default 60,
0 disables it), and it **empties the message for both sides** — text, image,
album, clip, voice, attachment and reactions — while the row stays as a tombstone
so the conversation still reads in order. The files are deleted from disk at that
moment. A reply that quoted it says "deleted message" instead of leaking the text
its author just removed.

`GET /api/messages` and `/api/messages/wait` both carry `rev`, a per-conversation
revision counter. It moves when a message is revoked or pinned — changes that do
not create a new message id, so a client watching only the last id would never
notice. When `rev` changes, the client reloads the thread.

`GET /api/messages` also returns `pinned[]`, the conversation's pinned messages
(oldest pin first, up to three), which the chat draws as a small bar above the
messages. Either side may pin or unpin; a taken-back message cannot be pinned.

Reading a conversation marks it read. Blocked users cannot exchange messages.

`GET /api/messages` also returns `unreadFrom`: the id of the first message that was
still unread when the request arrived (0 when nothing was unread). The SPA draws the
"Unread messages" divider there and scrolls to it instead of the very bottom.

`image` is a data URL (png/jpeg/gif/webp, up to `limits.maxMessageImageKB`) stored
under `/media/messages/`; animated GIFs keep animating in the chat. `replyTo` is
the id of a message from the same conversation and comes back as a `replyTo`
object (`id`, `from`, `body`, `image`, `mine`).

`audio` is a voice message: a data URL of a webm/ogg/mp4/wav recording (the server
sniffs the container, not the codec), at most `limits.maxVoiceKB` and
`limits.maxVoiceSec` seconds (`audioSec` carries the duration, 0 is tolerated and
clamped to 1). The file lands in `/media/messages/` and the message comes back with
`audio` and `audioSec`.

`video` is a short clip picked from the gallery: a data URL of webm/mp4/ogv, up to
`limits.maxMessageVideoKB`. It is sniffed by its container bytes, stored under
`/media/messages/` and played inline in the bubble. A message carries one clip at a
time (a clip and a photo album do not mix).

`file` is a generic attachment. The extension must be on the whitelist in
`Core/Media.cs` — documents, archives, audio, video and pictures. **Executables are
refused**: `.exe`, `.msi`, `.bat`, `.cmd`, `.com`, `.scr`, `.pif`, `.cpl`, `.apk`,
`.appx`, `.jar`, `.vbs`, `.ps1`, `.dll`, `.lnk`, `.hta`, `.iso`, `.dmg`, `.pkg` and
friends are not on the list, so an upload answers `400 unsupported-file` and the
client refuses the file before it is even read. Files are always served as
`application/octet-stream` with `Content-Disposition: attachment`, so a renamed
document can never execute on our origin.

Reactions: one per account per message from the fixed set ❤️ 👍 👎 😂 😀 😮 😢 🔥.
`POST /api/messages/react` sets, replaces or (same emoji) removes it; messages come
back with `reactions[{ emoji, count, mine }]`.

Post reactions are the same mechanism with a different set (👍 😂 😮 😢 🔥 🎉 — the
heart stays reserved for the like button) through `POST /api/reaction`.

`POST /api/messages/forward` copies a message you can see into another conversation.
Pictures, voice notes and files are duplicated on disk, so deleting either copy
never breaks the other. The copy carries `forwardedFrom { id, username,
displayName }` and forwarding an already forwarded message keeps the original
author.

`file` + `fileName` attach an arbitrary document (up to `limits.maxFileKB`). The
extension must be on a whitelist (pdf, txt/md/csv/json/xml, zip/7z/rar/tar/gz,
office documents, audio and video, raster images); anything else — html, js, exe —
is refused with `400 unsupported-file`. Attachments land in `/media/files/` and are
always served with `Content-Disposition: attachment` and a `default-src 'none';
sandbox` CSP, so an uploaded document can never run script on the origin. Messages
carry `file`, `fileName` and `fileSize`.

`images` sends an album: up to 6 pictures in one message (extra entries are
ignored). The first lands in `image` as usual and the rest come back as an
`images[]` array, so older clients still see one picture. Forwarding copies every
picture of the album, and deleting the message removes all of them.

`GET /api/messages/wait` and the chat head show `readUpTo`: the timestamp of the
newest message of yours the peer has read (empty when nothing is read yet).

`/api/messages/search` looks only inside the caller's own conversations (deleted
per-side messages are skipped) and is meant for the search box above the thread
list; every hit carries the peer summary so the SPA can link straight to the chat.

`/api/messages/wait` is the chat long poll: it holds the request (max 25s,
`ui.notifyWaitSec` by default) and answers as soon as a message newer than
`after` arrives, the peer starts or stops typing, or the read state of our last
message changes. `read` is the read receipt for our newest message; `typing`
comes from an in-memory registry (a few seconds, never persisted). When
`ui.liveNotifications=false` it answers immediately and the SPA polls instead.

### Feedback

| Method | Path | Body | Result |
| --- | --- | --- | --- |
| POST | `/api/feedback` | `kind`, `message`, `contact`, `page`, `website` | `{ ok, id }` |

Anonymous note to the operators — **no session required**, so the login screen can
use it too. The body is plain JSON (there is no secret in a bug report). `kind` is
`bug` / `idea` / `other`, `message` is capped at 2000 characters, `contact` and
`page` are optional and free text. `website` is a honeypot: a bot filling it gets
a normal-looking `{ ok: true }` and nothing is stored. A per-IP limit
(`limits.feedbackPerHour`, default 5) stops floods. Nothing links the note to an
account; only a hashed IP is kept for abuse handling.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/admin/feedback` | `status` (`new|read|closed`) | `{ items[], newCount }` |
| POST | `/api/admin/feedback/update` | `id`, `action` (`status|delete`), `status`, `note` | `{ ok }` |

Moderators can read feedback; the message, contact, page, user agent, an internal
note and who handled it are all shown in the admin board.

### Push notifications

A notification that arrives with the site closed. The server sends an **empty
signed push** (a "tickle") and the service worker fetches what is waiting: a push
message with an encrypted payload would need ECDH P-256 plus AES-128-GCM, and GCM
does not exist in .NET 4.0. A hand-written GCM is the kind of thing that looks
fine and then leaks, so it is not written.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/push` | — | `{ enabled, supported, publicKey, subscriptions[] }` |
| POST | `/api/push/subscribe` | `endpoint`, `p256dh`, `auth`, `agent` | `{ subscription }` |
| POST | `/api/push/unsubscribe` | `endpoint` (empty = all) | `{ removed }` |
| POST | `/api/push/test` | — | `{ sent, total }` |
| GET | `/api/push/pending` | `limit` | `{ items[], unread }` |

`publicKey` is the VAPID key as base64url — the `applicationServerKey` the browser
subscribes with. It is the uncompressed P-256 point (`0x04 || X || Y`), derived from
the private key in `[push] privateKey`, which is generated on first start.

`/api/push/pending` is what the service worker calls after a tickle. It arrives with
the session cookie like any other request, so there is no second token to leak, and
it returns only **unread** notifications. The worker skips anything it is already
showing by tag, so a repeated tickle cannot stack duplicates.

Delivery rules, from `Core/WebPush.cs`:

* an endpoint that answers `404` or `410` is deleted immediately — that is a
  browser that threw the subscription away;
* twelve consecutive failures also remove it, so a dead push service does not
  retry forever;
* the endpoint is a capability, so `GET /api/push` never returns it;
* a platform without CNG (Windows XP) reports `supported: false` instead of
  failing at the first message, and the settings page disables the switch with an
  explanation.

The VAPID token is an ES256 JWT signed with `ECDsaCng`. Note that CNG returns the
raw `R||S` signature while some runtimes wrap it in a DER SEQUENCE, so both forms
are accepted — the self-test signs and then verifies the token to prove the chain.

Config (`[push]`): `enabled`, `subject` (a `mailto:` or `https:` contact for the
push service), `ttlSec` and `maxPerUser`.

### Applications API

Third-party apps with OAuth-style consent. An app is registered by a developer,
gets a `clientId` and a secret (shown once, stored hashed), and asks for a list of
named scopes. A user approves a **subset** of them, receives a one-time code, and
the app trades that code plus its secret for a bearer token.

Scopes (`Core/AppScopes.cs`) — deliberately small, and there is no "everything":

| Scope | Lets the app |
| --- | --- |
| `profile` | read the user's id, username, display name and avatar |
| `wall.post` | publish a post as the user |
| `messages.read` | read a named conversation |
| `storage` | keep key/value data for that user (quota from `[apps]`) |
| `score` | submit a score and read the leaderboard |

Session endpoints (HMAC-signed like everything else):

| Method | Path | Body | Result |
| --- | --- | --- | --- |
| GET | `/api/apps` | — | `{ apps[], scopes[], canPublishHtml }` — the published catalogue |
| GET | `/api/apps/mine` | — | `{ apps[], grants[], scopes[], canPublishHtml }` |
| POST | `/api/apps/register` | `name`, `description`, `type`, `url`, `scopes` | `{ app, secret }` |
| POST | `/api/apps/update` | `id`, `name`, `description`, `url`, `scopes`, `published` | `{ app }` |
| POST | `/api/apps/delete` | `id` | `{ deleted, records }` |
| POST | `/api/apps/authorize` | `id`, `scopes` | `{ code, expires, scopes }` |
| POST | `/api/apps/revoke` | `id` | `{ revoked }` |
| GET | `/api/apps/scores` | `id`, `limit` | `{ scores[], mine }` |
| POST | `/api/apps/score` | `id`, `score`, `playId` | `{ score, rank, improved }` |
| POST | `/api/apps/play` | `id` | `{ playId, appId }` — opens a round of a built-in game |
| GET | `/api/minigames` | — | `{ enabled, games[{ id, name, description, icon, seconds, appId, best, top[] }] }` |

`scopes` is accepted as an array (what the SPA sends) or a comma separated string
(what curl and the CLI send). An app may only be approved for scopes it actually
asked for — `400 scope-not-offered` otherwise.

**Built-in mini-games are apps.** Each one (Snake, 2048, Memory, Minesweeper) is
seeded on first start as an `App` with `type: html`, `url: /play/mini/<id>`,
`builtin: true` and `owner: 0`. That is what gives them a leaderboard for free: the
score table, the rank and the catalogue plumbing are the Applications API, not a
second parallel system. Three consequences worth knowing:

- They never appear in `GET /api/apps` — "install" is the wrong verb for a game that
  is already there — and `POST /api/apps/update` / `delete` answer `400 builtin`.
- A score from a built-in game must name a **round**: `POST /api/apps/play` first,
  then `POST /api/apps/score` with that `playId`. A round pays out once, belongs to
  the account that opened it, and expires after 45 minutes. The point is not to prove
  a browser score is honest (it cannot) but to make a scripted leaderboard cost a
  request per entry instead of one loop.
- A third-party app scores exactly as before, with no `playId`: its number arrives
  from its own server with a token and there is no browser round to point at.

Rounds live in memory, not in a table: a play session is worth seconds, and a restart
ends every game in progress anyway.

**The token surface is different on purpose.** An external app cannot produce our
HMAC signatures, so it talks plain JSON with `X-App-Token`:

| Method | Path | Notes |
| --- | --- | --- |
| POST | `/api/apps/token` | `clientId`, `clientSecret`, `code` → `{ token, scopes, userId, user }` |
| GET | `/api/app/profile` | needs `profile` |
| GET | `/api/app/storage?key=` / POST | needs `storage`; POST takes `key`, `value` or `delete` |
| GET | `/api/app/scores` / POST `/api/app/score` | needs `score`; keeps the user's best |
| POST | `/api/app/post` | needs `wall.post`; publishes as the user |
| GET | `/api/app/messages?with=` | needs `messages.read` |

Rules:

* the code is valid for ten minutes and works **exactly once** — the token
  replaces it;
* revoking kills the token immediately (`401 bad-token`) without touching anybody
  else's install;
* **an HTML app runs on this site's own origin, so only staff may register or
  publish one** (`403 html-admin-only`). `.swf` and external apps do not need that;
* deleting an app removes its grants, its stored data and its scores in one go, and
  the response says how many rows went (`records`);
* app storage is per app **and** per user, so one install can never read another's.

Everything is off with `[apps] enabled=false`: the catalogue, the consent screen
and every app endpoint answer `403 apps-off`.

### Games and apps (one hub)

Games and apps are one place with tabs, not two menu entries: a game is an app
that happens to run in a frame. `#/games` and `#/apps` both render the same shell
(`AppsUI.hub`), so an old link still lands somewhere sensible:

| Tab | Shows |
| --- | --- |
| Games | the Flash shelf (`GamesUI.shelf`), searchable, with upload for authors |
| Apps | the published catalogue, plus what this account allowed |
| My apps | apps this account registered, with client ids and install counts |

The sidebar has one entry, not two. `GamesUI.shelf(container, query)` is exported
so the hub can drop the shelf into a tab; the standalone route still works.

### Voice channels

Named rooms, Discord-style. The row is only the sign on the wall; who is inside
comes from the live call registry, so occupancy is never stale after a restart.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/channels` | — | `{ channels[], maxMembers, canCreate }` |
| POST | `/api/channel/create` | `name`, `topic` | `{ channel }` |
| POST | `/api/channel/edit` | `id`, `name`, `topic`, `position` | `{ channel }` |
| POST | `/api/channel/delete` | `id` | `{ deleted, inside }` |

A channel row carries `id`, `name`, `topic`, `createdBy`, `created`, `position`,
`inside` (how many people are in it right now), `members[]` (their summaries) and
`canManage` (creator or administrator). The name doubles as the room name, so it is
a slug: lowercase letters, digits, `-`, `_`, `.`, 3–40 characters, and it cannot
start or end with `-` or `.`. A duplicate name is `409 name-taken`.

Rules worth knowing:

* renaming a channel that somebody is sitting in is refused with `409 in-use` —
  the room name is what their peer connections were built around;
* deleting a channel **does not** throw anybody out. The room lives in the call
  registry until the last person leaves; the row only disappears from the list.
  The response says how many were inside at that moment (`inside`);
* only the creator or an administrator may edit or delete one;
* a fresh install is seeded with `general`, `games` and `afk` so the page is not
  an empty box on day one. They are ordinary rows: rename, reorder, delete.

The page refreshes occupancy every 6 seconds while it is on screen. Joining a
channel is just `POST /api/call/start` with `room=<channel name>`.

### Calls

Voice and video calls plus conference rooms. The server never touches the media:
the browsers open a WebRTC peer connection to each other and the server only
relays the signalling (SDP offers/answers and ICE candidates) through the same
long-poll channel the chat uses.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| POST | `/api/call/start` | `with` (1:1) or `room` (conference), `video` | `{ call }` |
| POST | `/api/call/answer` | `id`, `accept` | `{ call }` |
| POST | `/api/call/leave` | `id` | `{ ended }` |
| POST | `/api/call/signal` | `id`, `to`, `payload` | `{ ok }` |
| POST | `/api/call/media` | `id`, `muted`, `video` | `{ ok }` |
| GET | `/api/call/wait` | `after`, `timeout` | `{ events[], latest, busy }` |
| GET | `/api/call/active` | — | `{ calls[] }` |
| GET | `/api/call/history` | `limit` | `{ calls[] }` |

`with` starts a 1:1 call: the callee gets an `incoming` event and answers with
`/api/call/answer`. `room` joins a named conference instead — everybody who types
the same name lands in the same call, the first one opens it and the rest get a
`joined` event so the others can offer to them. `payload` is an opaque JSON object
(`{kind, data}`) relayed verbatim to the peer; anything that is not a JSON object,
or is larger than 64 KB, is rejected. Only members of a call may signal inside it,
so a stranger cannot inject an offer.

`/api/call/wait` is a long poll over the caller's event queue (`incoming`,
`accepted`, `declined`, `joined`, `left`, `ended`, `media`, `signal`) and shares
the `maxActiveWaits` budget with the other long polls. Calls live only in memory:
a restart drops them, while the history (`calls.json`, last 500 records) survives
and is what `#/calls` shows. `limits.maxCallMembers` (default 8) caps a call.

Two rules keep rooms usable. A named room is **not** a ring, so the 45 s sweep
that drops an unanswered 1:1 call never touches it: one person waiting alone in a
channel is a normal state, and the next arrival walks into the same call instead
of opening a second one. And the call long poll doubles as a **heartbeat** — every
poll marks the caller as still present, and a member whose page stopped polling
for two minutes is dropped from a room, so a tab closed without hanging up does
not sit in the channel forever.

### ICE: why a call does or does not connect

The browsers get their ICE configuration from `handshake.site`, so the server never
touches the media but decides how hard the browsers try:

| Setting | Default | Meaning |
| --- | --- | --- |
| `limits.callStun` | three public STUN servers | Comma separated. Empty = LAN only, no external lookups. Several, because one being unreachable is common. |
| `limits.callTurn` | empty | Comma separated `turn:` / `turns:` URLs. **This is the only thing that works through a symmetric NAT**, which is what "the call never connects" usually means. |
| `limits.callTurnUser` / `callTurnPass` | empty | Credentials for the TURN server. They are handed to the browser on purpose — that is how WebRTC authenticates — so use a dedicated account with quotas. |
| `limits.callIcePolicy` | `all` | `all` tries a direct path and falls back to the relay; `relay` never leaves the TURN server. An unknown value falls back to `all`. |

The overlay is built to explain itself rather than sit at "connecting":

* every tile prints the selected candidate pair (`host → srflx`, `relay → relay`),
  the live bitrate, RTT and packet loss from `pc.getStats()`;
* a **22-second watchdog** marks a connection failed, because Chromium does not
  always fire `failed` — with no usable candidates it can stay at `connecting`
  forever;
* when a connection fails and no `callTurn` is configured, the tile says so
  instead of leaving the reader guessing;
* a **Reconnect** button rebuilds the peer connection without hanging up;
* simultaneous offers (glare) are resolved by user id — the higher id rolls its
  own offer back — so two people joining a room together cannot deadlock.

The server side of all that is one rule: `call/signal` relays SDP and candidates
verbatim, and `ApiRouter.Calls.cs` refuses anything that is not a JSON object.

### Flash games

Games are `.swf` files played by [Ruffle](https://ruffle.rs), a Flash player
compiled to WebAssembly. Ruffle is **vendored, not committed** (~28 MB of wasm):
run `tools\fetch-ruffle.ps1` once and it lands in `public/assets/vendor/ruffle/`.
Until then `site.gamesEnabled` is `false`, the shelf and every endpoint answer
`403 games-off`, and Admin → Settings shows a warning.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/games` | `user`, `q`, `before`, `limit` | `{ games[], total, hasMore, next }` |
| GET | `/api/game` | `id` | `{ game }` |
| POST | `/api/game/upload` | `data`, `title`, `description` | `{ game }` || POST | `/api/game/edit` | `id`, `title`, `description` | `{ game }` |
| POST | `/api/game/delete` | `id` | `{ id }` |
| POST | `/api/game/play` | `id` | `{ plays }` |
| POST | `/api/game/like` | `id` | `{ likes, liked }` |
| GET | `/play/<id>` | — | HTML player page |

`data` is a data URL. The server never trusts the extension or the claimed MIME:
the bytes must start with a real SWF signature (`FWS`/`CWS`/`ZWS` plus a Flash
version), otherwise the upload is rejected with `400 bad-swf`. Files are stored
as `/media/games/<random>.swf` and served as `application/octet-stream` with
`Content-Disposition: attachment`, `nosniff` and `default-src 'none'; sandbox`,
so a browser can never be talked into treating one as executable content.

`/play/<id>` is a standalone page that loads Ruffle and hands it the movie bytes.
The SPA embeds it in `<iframe sandbox="allow-scripts">`: the movie runs on an
opaque origin with no cookies, no `localStorage` and no handle on the parent
document, even through `ExternalInterface` (`allowScriptAccess` is off and
`openUrlMode` is `deny`). Limits: `limits.maxGameKB` (8192) per file and
`limits.maxGameFiles` (20) per account; `ui.gamesEnabled` hides the shelf.

Uploading is a privilege, not a right: `POST /api/game/upload` answers `403
no-permission` unless the account is an administrator or has `canGames`, which an
admin grants in Admin → Users ("Allow game uploads"). `GET /api/games` reports
`canUpload` so the client can hide the button. HTML apps (as opposed to sandboxed
`.swf`) will be admin-only once the applications API lands — see the roadmap.

### Gifts

A small built-in catalogue instead of uploads: every gift is a key, and the
server sends the icon name and colour so the client draws the tile itself.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/gifts` | `user`, `before`, `limit` | `{ gifts[], total, unseen, hasMore, next, canSend }` |
| GET | `/api/gifts/sent` | `before`, `limit` | `{ gifts[], hasMore, next }` |
| POST | `/api/gifts/send` | `to`, `kind`, `message`, `anonymous` | `{ gift }` |
| POST | `/api/gifts/seen` | `id` (0 = all) | `{ unseen }` |
| POST | `/api/gifts/delete` | `id` | `{ total }` |

`kind` must be one of the catalogue keys (`heart`, `cake`, `rocket`, ...), which
the SPA receives in the site payload. An anonymous gift carries `"from": null`
for everybody — including the recipient — and the notification shows "Someone",
so the promise holds on the server side and not just in the UI. Only the
recipient can hide a gift from their wall; the sender keeps it in `/api/gifts/sent`.
A profile payload gains `gifts` (the last six), `giftCount` and `canGift`.

Limits: `limits.giftPerHour` (default 30, 0 = off) per sender,
`limits.maxGiftMessage` (default 300) for the note, and `ui.giftsEnabled` to hide
the whole shop.

### Notifications

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/notifications` | `before`, `limit` | `{ notifications[], unread, hasMore, next }` |
| GET | `/api/notifications/wait` | `after`, `timeout` | `{ notifications[], unread, latest, live }` |
| POST | `/api/notifications/read` | `all` or `id` | `{ unread }` |

`/api/notifications/wait` is a long poll: it holds the request until a
notification newer than `after` appears or `timeout` seconds pass (capped at 25,
default `ui.notifyWaitSec`). The SPA keeps a single loop open so likes, comments
and mentions pop up instantly. When `ui.liveNotifications=false` the endpoint
answers immediately and the SPA goes back to plain polling.

Long polls park a thread, so the server caps how many may wait at once (48
across notifications and chats). Above the cap a request answers at once with
`"busy": true`; the SPA backs off for a few seconds and retries. Admin -> Overview
shows the current number of parked waits, free worker threads and process memory.

`notifyMute` in `/api/settings` is the list of notification types the user does
not want: `like`, `comment`, `friend`, `message`, `wall`, `group`, `mention`,
`badge`. `admin` and `system` can never be muted.

Types: `like`, `comment`, `friend`, `message`, `wall`, `group`, `mention`, `badge`, `admin`, `report`, `system`.

### Groups

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/groups` | — | `{ groups[] }` |
| POST | `/api/groups` | `name`, `description`, `visibility` | `{ group }` (same as create) |
| GET | `/api/group` | `id` | `{ group, posts[], members[] }` |
| POST | `/api/group/create` | `name`, `description`, `visibility` | `{ group }` |
| POST | `/api/group/join` | `id` | `{ group }` |
| POST | `/api/group/leave` | `id` | `{ group }` (owner cannot leave) |
| GET | `/api/group/feed` | `id`, `before`, `limit` | `{ group, posts[], hasMore, next }` |
| POST | `/api/group/edit` | `id`, `name`, `description`, `visibility`, `postPolicy` | `{ group }` |
| POST | `/api/group/avatar` | `id`, `data` (data URL) | `{ avatar }` |
| POST | `/api/group/kick` | `id`, `user` | `{ group }` |

Only the group owner (or an administrator) may edit a group, change its picture or
remove a member; the owner can never be removed. Editors may also remove ordinary
members, but only the owner may remove another editor.

### Stories

Photos and short clips that disappear after a while. Everything here is
time-sensitive: an expired story is invisible to every endpoint even before the
supervisor deletes its file.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/stories` | — | `{ groups[], canPost, leftToday }` |
| GET | `/api/story` | `id` | `{ story }` |
| GET | `/api/story/viewers` | `id` | `{ viewers[] }` (author only) |
| POST | `/api/story/add` | `image` **or** `video`, `caption` | `{ story }` |
| POST | `/api/story/seen` | `id` | `{ ok }` |
| POST | `/api/story/delete` | `id` | `{ id }` |

`groups` is the bar above the feed: one entry per author with at least one live
story, own stories first, then friends, then everybody else. Each group carries
`mine`, `unseen` and the stories in play order (oldest first).

A story is either a photo or a clip, never both: the server checks the bytes
(`PNG/JPEG/GIF/WebP` for photos, `EBML`/`ftyp`/`Ogg` for clips) and rejects anything
else, so a renamed `.html` is not accepted. `expiresIn` is computed on every read,
`/api/story/viewers` refuses anybody but the author, and an author never appears in
their own viewer list.

Limits: `limits.storyHours` (24, 1-168), `limits.maxStoryKB` (4096),
`limits.maxStoryVideoKB` (10240), `limits.storyPerDay` (20, 0 = no limit) and
`limits.maxStoryCaption` (200). `ui.storiesEnabled` hides the whole bar. Files live
in `data/media/stories/` and are deleted by the supervisor when the story expires,
so the folder does not grow with things nobody can see.

### Photo albums

Albums are named buckets of photo posts. They never own a file: moving a picture
between albums changes one field on the post, and deleting an album leaves every
photo on the wall.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/albums` | `user` | `{ user, albums[], canCreate }` |
| GET | `/api/album` | `id`, `before`, `limit` | `{ album, photos[], hasMore, next }` |
| POST | `/api/album/save` | `id` (0 = new), `name`, `description` | `{ album }` |
| POST | `/api/album/delete` | `id` | `{ id }` |
| POST | `/api/album/assign` | `post`, `album` (0 = take out) | `{ post, album }` |
| GET | `/api/album/unfiled` | `before`, `limit` | `{ photos[], next }` |

Only the owner may rename, delete or fill an album, and only the author of a photo
may move it. `album.cover` falls back to the first picture when no explicit cover is
set. Deleting an album detaches its photos (`album` becomes 0) instead of deleting
them; deleting a photo just leaves a gap in the album. A profile may have up to 60
albums.

### Communities

A community is a group with roles, a join-request queue and post moderation.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| POST | `/api/group/role` | `id`, `user`, `role` (`editor`/`member`) | `{ group, members }` |
| POST | `/api/group/request` | `id`, `cancel` | `{ group }` |
| GET | `/api/group/requests` | `id` | `{ requests[] }` |
| POST | `/api/group/answer` | `id`, `user`, `accept` | `{ group }` |
| GET | `/api/group/pending` | `id` | `{ group, posts[] }` |
| POST | `/api/group/review` | `id`, `post`, `approve` | `{ approved, pending }` |

Roles are `owner` (the creator, cannot be demoted or removed), `editor` (may
approve posts, answer requests, remove ordinary members) and `member`. Site
moderators count as editors everywhere. An editor may promote others, but only the
owner may demote an editor — otherwise two editors could demote each other in a
loop.

`visibility=private` turns joining into a request: `/api/group/join` returns
`requested: true` and the editors get a notification. An outsider still sees the
name, the description and a "ask to join" button, but the wall and the member list
come back empty with `limited: true`.

`postPolicy` decides who writes: `all` (any member), `editors` (only moderators) or
`review` (members, but the post is stored with `pending: true` and stays invisible
until an editor approves it in the queue). A queued post is hidden from every
feed, from `/api/post` and from search; approving it publishes it with a fresh
timestamp, rejecting it deletes the post and its image.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/tag` | `tag`, `before`, `limit` | `{ tag, posts[], hasMore, next }` |
| GET | `/api/tags` | - | `{ tags[{ tag, count }] }` (top 20 public tags) |

`#hashtags` in a post body are extracted server side; `#tag` matches only the exact
tag, not a longer word that starts with it. `@username` mentions create a `mention`
notification for every mentioned user (at most 10 per post/comment, never yourself).

### Media library

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/media` | `kind` (`audio|video`), `user` | `{ items[], user? }` |
| POST | `/api/media/upload` | `kind`, `fileName`, `data`, `title`, `artist`, `duration` | `{ item }` |
| POST | `/api/media/delete` | `id` | `{ ok }` |
| POST | `/api/media/edit` | `id`, `title`, `artist`, `description` | `{ item }` |
| POST | `/api/game/cover` | `id`, `data` (data URL, empty clears) | `{ game }` |
| POST | `/api/profile/cover` | `data` (data URL, empty clears) | `{ cover }` |
| POST | `/api/media/save` | `id` | `{ item }` (copy on your own shelf) |
| GET | `/api/playlists` | `user` (optional) | `{ playlists[{ id, name, count, mine, created, updated }] }` |
| GET | `/api/playlist` | `id` | `{ id, name, items[] }` |
| POST | `/api/playlist/save` | `id`, `name` | `{ id, name, count }` |
| POST | `/api/playlist/delete` | `id` | `{ ok }` |
| POST | `/api/playlist/item` | `id`, `media`, `add` | `{ ok }` |

Every account has a music and a video shelf. `GET /api/media` without `user`
returns the shared shelf (everything, with `mine` telling what is yours and
`ownerName` saying whose it is); with `user` it returns that person's library, and a
private profile hides it. The SPA's "My library" tab always passes `user`, so the
page never mixes your files with everybody else's.
`/api/media/edit` renames a track (`title`, `artist`) or a clip (`title`,
`description`) and is owner-only; games are edited through `/api/game/edit`.
Uploads are data URLs of real audio/video containers — `limits.maxAudioKB` /
`maxVideoKB` (10240 = 10 MB) cap the size and `maxAudioFiles` / `maxVideoFiles`
the count, all editable in Admin → Settings. A file whose extension does not
belong to the requested kind is refused, so a "video" upload can never smuggle in
a document.
Files live under `/media/library/` and are served inline with the type derived
from the extension, which is what lets the browser play them.

`POST /api/media/save` copies somebody else's track to your own shelf: the record
points at the same file and remembers `savedFrom` (the original owner). Files are
reference counted, so deleting one copy only removes the file from disk when no
shelf points at it any more.

Playlists group media ids in play order (max 200 items, 50 playlists per account).
They are private to their owner; a deleted track simply disappears from the list.

### Search

One box over everything the viewer may see. Every branch reuses the same
visibility rules as the normal endpoints, so search can never reveal something that
could not be opened directly.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/search/all` | `q`, `kind`, `author`, `with`, `since`, `until`, `before`, `limit` | `{ q, kind, users[], posts[], comments[], messages[], groups[], games[], counts{}, postsMore, commentsMore, messagesMore }` |
| GET | `/api/search/posts` | `q`, `author`, `tag`, `media`, `since`, `until`, `sort` | `{ posts[], hasMore, next }` |
| GET | `/api/search` | `q` | `{ users[], posts[] }` |

`kind` is `all` (default), `posts`, `comments`, `messages`, `people`, `groups` or
`games`; `counts` always carries the number found per section, so the client can
label its tabs. `q` needs at least two characters unless a filter is set, otherwise
the request is refused with `400 empty-search`. `since`/`until` accept
`YYYY-MM-DD` (until means the whole day) or a full ISO stamp.

What each branch enforces:

* **posts** - the same `PostFilter` and `VisibleTo` as the feed, so friends-only,
  private and queued community posts stay hidden.
* **comments** - a comment is visible only when its post is; the store checks the
  parent before returning a hit, and the hit carries a `postPreview` for context.
* **messages** - only the viewer's own conversations, and only messages they have
  not deleted. There is no way to search somebody else's chat.
* **people** - filtered by `CanViewProfile`, so a private profile does not leak its
  display name.
* **groups** - closed communities are only findable by their members.
* **games** - only when the games shelf is on.

Rate limited by `limits.searchPerMin` (60/min) shared with the older endpoints.

### Drafts and scheduling

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/drafts` | — | `{ drafts[], scheduled[] }` |
| POST | `/api/drafts/save` | `id`, `body`, `video`, `visibility`, `wall`, `group`, `poll` | `{ id, updated }` |
| POST | `/api/drafts/delete` | `id` | `{ ok }` |

A draft keeps the text, video link, visibility, target wall/group and a poll; pictures
are intentionally not stored so the JSON tables stay small. Saving with an `id`
updates that draft, without one creates a new draft (max 50 per account). Drafts are
private to their author.

`scheduledFor` on `POST /api/post` postpones publication: an ISO timestamp in the
future (at most a year ahead). A scheduled post is invisible to everybody — its
author included — until the server's scheduler thread publishes it (it also
publishes anything that came due while the server was down). The author sees
pending posts in `GET /api/drafts` under `scheduled[]`, and every post carries
`scheduledFor` (empty once published).

### Misc

| Method | Path | Result |
| --- | --- | --- |
| GET | `/api/online` | `{ users[], online, total }` |
| GET | `/api/stats` | counters + `days[]` (7-day visit graph) |
| POST | `/api/report` | `{ id }` — body `type` (`post|comment|user|message|sticker`), `target`, `reason` |

A `sticker` report targets a **pack id** (the number, not `u12`). The server refuses a
pack the reporter cannot see, so the queue cannot be used to probe for private packs by
id, and a moderator holding the `stickers` right gets these reports in their
notifications alongside the administrators.

---

## Admin endpoints

**They exist only on the admin board** (`server.adminPort`, default `55160`).
On the public port `/api/admin/…` answers `404 unknown-endpoint`, exactly like a
typo — the shape of the admin surface is not discoverable from outside.

Moderator: `overview`, `users`, `reports`, `report`, `logs`.
Administrator: additionally `user` (destructive actions), `broadcast`, `reload`,
`backup`, `repair`.

| Method | Path | Body / query | Result |
| --- | --- | --- | --- |
| GET | `/api/admin/overview` | — | counts, storage, uptime, `recentUsers`, `topUsers`, `reports`, `logs`, `config` |
| GET | `/api/admin/users` | `q`, `filter`, `offset`, `limit` | `{ users[], total, offset, filter, hasMore }` |
| POST | `/api/admin/user` | `id`, `action`, `reason`, `days`, `role` | `{ user }` or `{ recoveryCode }` |
| GET | `/api/admin/reports` | `status=open|closed` | `{ reports[] }` |
| POST | `/api/admin/report` | `id`, `note` | `{ ok }` |
| POST | `/api/admin/broadcast` | `text` | `{ delivered }` |
| GET | `/api/admin/logs` | `since`, `limit`, `level`, `category` | `{ entries[], lastSeq }` |
| GET | `/api/admin/storage` | `limit` (cap for the lists, default 20) | media totals, `folders[]`, `biggest[]`, `orphans[]`, `missing[]`, plus `cleanupDays` / `cleanupMax` |
| POST | `/api/admin/storage/orphans/preview` | `olderThanDays` | what a cleanup would delete: `{ olderThanDays, count, bytes, limit, capped, listed, files[] }` — deletes nothing |
| POST | `/api/admin/storage/orphans/delete` | `olderThanDays` | `{ deleted, bytes, eligible, limit, capped, remaining, olderThanDays }` |
| GET | `/api/admin/stickers` | `q`, `before`, `limit` | `{ packs[{ id, name, shared, owner, count, reports, preview[] }], total, hasMore, next }` |
| POST | `/api/admin/stickers/delete` | `id`, `reason` | `{ deleted, files, closedReports }` |
| POST | `/api/admin/reload` | — | `{ warnings[] }` (port/bind/root need a restart) |
| POST | `/api/admin/backup` | — | `{ path }` |
| POST | `/api/admin/repair` | — | storage state after a forced save |
| GET | `/api/admin/user` | `id` | user, `sessions`, `bookmarks`, role policy flags |
| GET | `/api/admin/settings` | — | the whole config, grouped for the Settings tab |
| POST | `/api/admin/settings/save` | grouped config | `{ warnings[] }` (written back to `config.ini`) |
| POST | `/api/admin/badges/recalc` | — | `{ granted, users }` |
| POST | `/api/admin/notify-test` | — | `{ id }` (sends a system notification to yourself, handy to verify live delivery) |
| POST | `/api/admin/warn` | `id`, `reason` | `{ user }` — needs the `warn` right |
| POST | `/api/admin/mute` | `id`, `hours` (0 = lift), `reason` | `{ user }` — needs the `mute` right |

`action`: `ban` (`days` 0 = forever) · `unban` · `role` (`user|moderator|admin`) ·
`grant-admin` · `revoke-admin` · `grant-mod` · `badge` (`badge`, `on`) ·
`warn` · `perms` (`perms[]`) · `reset` (new recovery code) · `delete` (soft delete) ·
`purge` (hard delete).

Guards: the last administrator cannot be banned, demoted or deleted; nobody can
ban or delete themselves; role changes respect `allowRoleChange`, `allowSelfDemote`
and `protectLastAdmin` from the config. A janitor can never act on an administrator.

`filter` on the user list is `banned` · `staff` · `online` · `deleted`, and it runs
**on the server**, before paging: filtering a page in the browser would show three
rows and claim there is nothing more. `online` ignores `hideOnline` on purpose — an
administrator is asking who is actually connected, not what the site admits publicly.

**The storage audit** (`GET /api/admin/storage`) walks `data/media` once and compares
it with every record that can point at a file (avatars, covers, post images, message
attachments and albums, stories, library items, group and album covers). It answers
four questions and nothing else: how much each folder holds, the biggest files, files
no record references, and records whose file is gone (`missing[]`, capped at 500 so a
wiped folder cannot produce a huge reply). It is **read-only by design** — an audit
that also deletes is one nobody dares run on a live server. Deleting a post or
replacing an avatar removes the old file, but not every path does: an account purge
drops the rows and leaves the pictures on disk, and a crash between the write and the
save leaves a file nobody points at. `orphans` is where that space shows up.

**Cleaning orphans** is a separate pair of calls, and neither one takes a file list
from the client. `POST /api/admin/storage/orphans/preview` is a dry run: it re-scans,
keeps the orphans older than `olderThanDays` (default `ui.storageCleanupDays`, 7) and
returns them with `count` / `bytes` totals — the `files[]` list stops at 200 entries
while the totals stay exact, so a folder of fifty thousand files cannot produce a
fifty thousand line reply. `POST /api/admin/storage/orphans/delete` scans **again** at
delete time and removes only files that are still unreferenced and still older than
the threshold; a list of paths in the body is ignored, because the browser's preview
may be minutes old and in that time a file could have become referenced. One call
deletes at most `ui.storageCleanupMax` files (1–5000, default 500) and says so with
`capped` / `remaining`, so a single click cleans a batch instead of emptying a folder.
Every batch writes one `STORAGE` warning with the count and the bytes.

### Janitors (granular moderator rights)

`moderator` used to be all-or-nothing. A moderator now carries a set of flags in
`user.perms` (one flat comma separated string, so there is no schema to migrate):

| Flag | Unlocks |
| --- | --- |
| `posts` | remove or edit anybody's post, comment, story or game; pin on any wall |
| `reports` | `GET /api/admin/reports`, `POST /api/admin/report` |
| `warn` | `POST /api/admin/warn` |
| `mute` | `POST /api/admin/mute` |
| `feedback` | `GET /api/admin/feedback`, `POST /api/admin/feedback/update` |
| `users` | `GET /api/admin/users`, `GET /api/admin/user` |
| `logs` | `GET /api/admin/logs` |
| `games` | upload `.swf` files, exactly like `canGames` |
| `stickers` | `GET /api/admin/stickers`, `POST /api/admin/stickers/delete` — review and remove uploaded packs |

An administrator always passes every check. A moderator with an **empty** set keeps
every right, which is exactly how moderators behaved before this feature — only a
moderator somebody deliberately narrowed is limited. `MeView` and `UserView` return
the effective set as `perms[]`, and the admin UI hides the tabs a janitor cannot open.

A mute (`POST /api/admin/mute`) is chat-only: `/api/messages/send` answers
`403 muted` with the reason until the moment passes, while posting and commenting
stay available. The victim sees `mutedUntil` and `muteReason` in `/api/me`.

---

## Static surface

| Path | Notes |
| --- | --- |
| `/` | `public/index.html` |
| `/assets/…` | CSS/JS/SVG, ETag + gzip, `no-cache` revalidation |
| `/media/avatars/…`, `/media/posts/…` | uploaded images, `nosniff`, `inline` |
| `/robots.txt`, `/manifest.webmanifest`, `/favicon.ico` | small extras |
| anything else | `404.html` for `Accept: text/html`, otherwise `404` text |

There is no SPA fallback: routes live in the URL hash, so the proxy never has to
rewrite deep links.
