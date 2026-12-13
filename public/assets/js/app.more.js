/* =========================================================================
   Social SPA - remaining views: friends, people, messages, groups,
   notifications, settings, admin, search. Loaded after app.js.
   ========================================================================= */
(function () {
  'use strict';

  var T = App.T;
  var state = App.state;
  var views = App.views;

  function card(title, iconName, body, right) {
    return '<div class="card"><div class="card-h">' + UI.icon(iconName) + ' ' + UI.esc(title) +
      (right ? '<span class="right">' + right + '</span>' : '') + '</div>' +
      '<div class="card-b">' + body + '</div></div>';
  }

  function spinnerCard() {
    return '<div class="card"><div class="card-b center" style="padding:26px">' + UI.spinner() + '</div></div>';
  }

  function actionCard(u) {
    var isSelf = state.user && Number(u.id) === Number(state.user.id);
    if (isSelf) {
      return '<div class="user-card"><a href="#/profile/' + u.id + '">' + UI.avatar(u, 52) + '</a>' +
        '<a class="name" href="#/profile/' + u.id + '">' + UI.esc(u.displayName) + '</a>' +
        '<div class="sub">' + T('common.you') + '</div>' +
        '<a class="btn btn-sm" href="#/profile/' + u.id + '">' + T('nav.profile') + '</a></div>';
    }
    var a = '';
    if (u.isFriend) {
      a = '<a class="btn btn-sm" href="#/im/' + u.id + '">' + T('profile.message') + '</a>' +
          '<button class="btn btn-sm friend-action" data-user="' + u.id + '" data-action="remove">' + T('profile.removeFriend') + '</button>';
    } else if (u.requestPending) {
      a = '<button class="btn btn-sm friend-action" data-user="' + u.id + '" data-action="remove">' + T('profile.cancelRequest') + '</button>';
    } else if (u.incomingRequest) {
      a = '<button class="btn btn-sm btn-ok friend-action" data-user="' + u.id + '" data-action="accept">' + T('profile.accept') + '</button>' +
          '<button class="btn btn-sm friend-action" data-user="' + u.id + '" data-action="decline">' + T('profile.decline') + '</button>';
    } else {
      a = '<button class="btn btn-sm friend-action" data-user="' + u.id + '" data-action="request">' + T('profile.addFriend') + '</button>';
    }
    return '<div class="user-card"><a href="#/u/' + encodeURIComponent(u.username) + '">' + UI.avatar(u, 52) + '</a>' +
      '<a class="name" href="#/u/' + encodeURIComponent(u.username) + '">' + UI.esc(u.displayName) + '</a>' +
      '<div class="sub">' + (u.online ? T('profile.online') : '@' + UI.esc(u.username)) + '</div>' +
      '<div style="display:flex;gap:4px;flex-wrap:wrap;justify-content:center">' + a + '</div></div>';
  }

  // --------------------------------------------------------------- friends

  views.friends = function (main, r) {
    var userId = App.qs('user');
    main.innerHTML = spinnerCard();
    Api.request('GET', '/api/friends' + (userId ? '?user=' + encodeURIComponent(userId) : ''), null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var self = data.user && data.user.id === (state.user && state.user.id);
      var friends = data.friends || [];
      var incoming = data.incoming || [];
      var outgoing = data.outgoing || [];
      var tab = App.qs('tab') || 'all';
      var html = '<div class="card"><div class="card-h">' + UI.icon('user-group') + ' ' + T('friends.title') +
        ' <span class="right">' + (data.total || 0) + '</span></div><div class="card-b">';
      if (self) {
        html += '<div class="feed-tabs" style="margin-bottom:10px">' +
          '<a class="tab2' + (tab === 'all' ? ' active' : '') + '" href="#/friends?tab=all">' + T('friends.all') + ' (' + friends.length + ')</a>' +
          '<a class="tab2' + (tab === 'incoming' ? ' active' : '') + '" href="#/friends?tab=incoming">' + T('friends.incoming') + ' (' + incoming.length + ')</a>' +
          '<a class="tab2' + (tab === 'outgoing' ? ' active' : '') + '" href="#/friends?tab=outgoing">' + T('friends.outgoing') + ' (' + outgoing.length + ')</a>' +
          '</div>';
      }
      var list = tab === 'incoming' ? incoming : tab === 'outgoing' ? outgoing : friends;
      if (!list.length) html += UI.empty('user-group', T('friends.empty'), T('friends.emptyHint'));
      else {
        html += '<div class="user-grid">';
        for (var i = 0; i < list.length; i++) html += actionCard(list[i]);
        html += '</div>';
      }
      html += '</div></div>';
      main.innerHTML = html;
      App.bindFriendActions(main);
    });
  };

  // ---------------------------------------------------------------- people

  views.people = function (main, r) {
    var q = App.qs('q') || '';
    state.people = { q: q, offset: 0, users: [], total: 0, loading: false };
    main.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('users') + ' ' + T('people.title') + '</div><div class="card-b">' +
      '<form id="people-search" style="display:flex;gap:7px;margin-bottom:10px">' +
      '<input class="input" id="people-q" type="search" placeholder="' + UI.attr(T('people.search')) + '" value="' + UI.attr(q) + '">' +
      '<button class="btn btn-primary" type="submit">' + T('common.search') + '</button></form>' +
      '<div id="people-list"></div><div id="people-more"></div></div></div>';
    var form = document.getElementById('people-search');
    form.addEventListener('submit', function (e) {
      e.preventDefault();
      var v = document.getElementById('people-q').value.trim();
      App.go('#/people' + (v ? '?q=' + encodeURIComponent(v) : ''));
    });
    loadPeople(false);
  };

  function loadPeople(more) {
    if (state.people.loading) return;
    state.people.loading = true;
    var box = document.getElementById('people-list');
    var moreBox = document.getElementById('people-more');
    if (moreBox) moreBox.innerHTML = '<div class="center" style="padding:8px">' + UI.spinner() + '</div>';
    var url = '/api/people?limit=24&offset=' + (more ? state.people.offset : 0) + (state.people.q ? '&q=' + encodeURIComponent(state.people.q) : '');
    Api.request('GET', url, null, function (err, data) {
      state.people.loading = false;
      if (err) { if (moreBox) moreBox.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var users = data.users || [];
      state.people.total = data.total || 0;
      state.people.offset = (more ? state.people.offset : 0) + users.length;
      state.people.users = more ? state.people.users.concat(users) : users;
      if (!more) {
        if (!users.length) box.innerHTML = UI.empty('users', T('people.empty'));
        else {
          var h = '<div class="user-grid">';
          for (var i = 0; i < users.length; i++) h += actionCard(users[i]);
          h += '</div>';
          box.innerHTML = h;
        }
      } else {
        for (var j = 0; j < users.length; j++) box.querySelector('.user-grid').insertAdjacentHTML('beforeend', actionCard(users[j]));
      }
      App.bindFriendActions(box);
      if (moreBox) {
        moreBox.innerHTML = data.hasMore ? '<button class="load-more" id="people-load">' + T('people.loadMore') + '</button>' : '';
        var b = document.getElementById('people-load');
        if (b) b.addEventListener('click', function () { loadPeople(true); });
      }
    });
  }

  // -------------------------------------------------------------- messages

  var EMOJI = ['😀', '😄', '😁', '😆', '😅', '😂', '🙂', '😉', '😊', '😍', '😘', '😗', '😎', '🤔', '😐', '😴',
    '😢', '😭', '😤', '😡', '🤯', '😱', '🤗', '🤫', '🙄', '😬', '🤐', '😷', '🤒', '🥳', '🥺', '😇',
    '👍', '👎', '👌', '✌️', '🤞', '🤝', '👏', '🙌', '🙏', '💪', '👀', '🧠', '❤️', '🧡', '💛', '💚',
    '💙', '💜', '🖤', '💔', '💯', '🔥', '✨', '🎉', '🎁', '☕', '🍕', '🍺', '🌙', '☀️', '⚡', '💤',
    '🐱', '🐶', '🦊', '🐻', '🐼', '🦄', '🌈', '⭐', '🚀', '💻', '🎮', '🎧', '📷', '📌', '✅', '❌'];

  var IMG_RE = /^(https?:\/\/[^\s]+\.(?:png|jpe?g|gif|webp|avif))(\?\S*)?$/i;
  var VID_RE = /^(https?:\/\/[^\s]+\.(?:mp4|webm|ogv))(\?\S*)?$/i;

  // One document listener closes the sticker picker, registered once here rather
  // than inside bindChat: a new conversation would otherwise add another copy.
  document.addEventListener('click', function (e) {
    var pop = document.getElementById('chat-stickers');
    if (!pop || pop.className.indexOf('hidden') >= 0) return;
    var btn = document.getElementById('chat-sticker-btn');
    if (btn && (btn === e.target || (btn.contains && btn.contains(e.target)))) return;
    if (pop.contains && pop.contains(e.target)) return;
    pop.className = 'sticker-pop hidden';
  });

  // Same idea for the attach menu. This used to be bound inside bindChat, which
  // runs on every conversation render, so each chat you opened added another
  // document listener that was never removed and kept its own detached menu alive.
  document.addEventListener('click', function (e) {
    var menu = document.getElementById('chat-attach-menu');
    if (!menu || menu.className.indexOf('hidden') >= 0) return;
    var btn = document.getElementById('chat-attach-btn');
    if (btn && (btn === e.target || (btn.contains && btn.contains(e.target)))) return;
    if (menu.contains && menu.contains(e.target)) return;
    menu.className = 'attach-menu hidden';
  });

  // Per-conversation drafts. Text you typed and did not send is the most annoying
  // thing to lose, and switching threads to check something is exactly when it
  // happens, so the draft is kept per peer in localStorage - it survives a reload,
  // a route change and closing the tab.
  function draftKey(withId) { return 'social.draft.' + withId; }

  function getDraft(withId) {
    try { return localStorage.getItem(draftKey(withId)) || ''; } catch (e) { return ''; }
  }

  function setDraft(withId, text) {
    try {
      if (text && String(text).trim()) localStorage.setItem(draftKey(withId), String(text));
      else localStorage.removeItem(draftKey(withId));
    } catch (e) { }
  }

  function msgPreview(m) {    var body = String((m && m.body) || '').replace(/\s+/g, ' ').trim();
    if (body) return body.substring(0, 60);
    if (m && m.sticker) return T('messages.sticker');
    if (m.file) return T('messages.file');
    if (m && m.images && m.images.length) return T('messages.album', m.images.length + 1);
    if (m && m.audio) return T('messages.voice');
    if (m && m.image) return T('messages.photo');
    return '';
  }

  function fileIcon(name) {
    var ext = String(name || '').toLowerCase().match(/\.([a-z0-9]+)$/);
    var e = ext ? ext[1] : '';
    if (e === 'pdf') return 'file-pdf';
    if (e === 'zip' || e === 'rar' || e === '7z' || e === 'tar' || e === 'gz') return 'file-zipper';
    if (e === 'doc' || e === 'docx' || e === 'odt' || e === 'txt' || e === 'md' || e === 'rtf') return 'file-lines';
    if (e === 'xls' || e === 'xlsx' || e === 'ods' || e === 'csv') return 'file-excel';
    if (e === 'ppt' || e === 'pptx') return 'file-powerpoint';
    if (e === 'mp3' || e === 'm4a' || e === 'ogg' || e === 'wav' || e === 'flac' || e === 'opus') return 'file-audio';
    if (e === 'mp4' || e === 'webm' || e === 'mkv' || e === 'mov') return 'file-video';
    if (e === 'png' || e === 'jpg' || e === 'jpeg' || e === 'gif' || e === 'webp' || e === 'svg') return 'file-image';
    return 'file';
  }

  function fileCardHtml(m) {
    var url = UI.safeUrl(m.file);
    if (!url) return '';
    var name = m.fileName || T('messages.file');
    return '<a class="msg-file" href="' + UI.attr(url) + '" download="' + UI.attr(name) + '" target="_blank" rel="noopener noreferrer">' +
      UI.icon(fileIcon(name)) +
      '<span class="msg-file-main"><b>' + UI.esc(name) + '</b>' +
      '<span>' + UI.esc(m.fileSize ? UI.bytes(m.fileSize) : '') + '</span></span>' +
      UI.icon('download') + '</a>';
  }

  function fmtSec(sec) {
    var s = Math.max(0, Math.round(Number(sec) || 0));
    var m = Math.floor(s / 60);
    var r = s % 60;
    return m + ':' + (r < 10 ? '0' + r : r);
  }

  function dayLabel(iso) {
    var d = new Date(iso);
    if (isNaN(d.getTime())) return '';
    var now = new Date();
    var start = function (x) { return new Date(x.getFullYear(), x.getMonth(), x.getDate()).getTime(); };
    var diff = Math.round((start(now) - start(d)) / 86400000);
    if (diff === 0) return T('messages.today');
    if (diff === 1) return T('messages.yesterday');
    return UI.formatDate(iso);
  }

  function msgBodyHtml(text) {
    var raw = String(text || '').trim();
    if (!raw) return '';
    if (IMG_RE.test(raw)) {
      return '<img class="msg-img" src="' + UI.attr(raw) + '" alt="" loading="lazy">';
    }
    if (VID_RE.test(raw)) {
      return '<video class="msg-video" controls preload="metadata" src="' + UI.attr(raw) + '"></video>';
    }
    return UI.linkify(text).replace(/\n/g, '<br>');
  }

  function bubbleHtml(m, other) {
    var mine = !!m.mine;
    var u = mine ? state.user : other;
    // A message taken back by its author is a tombstone for both sides: no text,
    // no media, and the row stays so the conversation still reads in order.
    if (m.revoked) {
      return '<div class="bubble-row' + (mine ? ' mine' : '') + '" data-id="' + m.id + '">' + UI.avatar(u, 26) +
        '<div class="bubble revoked">' +
        '<div class="msg-text msg-tombstone">' + UI.icon('ban') + ' ' +
        UI.esc(mine ? T('messages.revokedMine') : T('messages.revokedTheirs')) + '</div>' +
        '<div class="msg-foot"><span class="time">' + UI.formatTime(m.created) + '</span></div>' +
        '</div></div>';
    }
    var quote = '';
    if (m.replyTo) {
      var q = m.replyTo;
      var qname = q.mine ? T('common.you') : UI.esc(other.displayName || other.username);
      quote = '<div class="msg-quote"><b>' + qname + '</b><span>' +
        (q.revoked ? '<i class="muted">' + UI.esc(T('messages.revokedShort')) + '</i>'
                   : UI.esc(q.body || (q.image ? T('messages.photo') : ''))) + '</span></div>';
    }
    var img = UI.safeUrl(m.image);
    var voice = UI.safeUrl(m.audio);
    var album = [];
    if (img) album.push(img);
    if (m.images && m.images.length) {
      for (var ai = 0; ai < m.images.length; ai++) {
        var one = UI.safeUrl(m.images[ai]);
        if (one) album.push(one);
      }
    }
    var clip = UI.safeUrl(m.video);
    var media = '';
    if (clip) {
      media = '<video class="msg-video" controls preload="metadata" playsinline src="' + UI.attr(clip) + '"></video>';
    } else if (album.length === 1) {
      media = '<img class="msg-img" src="' + UI.attr(album[0]) + '" alt="" loading="lazy" data-zoom="1">';
    } else if (album.length > 1) {
      media = '<div class="msg-album n' + Math.min(album.length, 4) + '">';
      for (var bi = 0; bi < album.length; bi++) {
        media += '<img src="' + UI.attr(album[bi]) + '" alt="" loading="lazy" data-zoom="1">';
      }
      media += '</div>';
    }
    var fwd = '';
    if (m.forwardedFrom) {
      var fn = m.forwardedFrom.displayName || m.forwardedFrom.username || '?';
      fwd = '<div class="msg-forwarded">' + UI.icon('share') + ' ' +
        UI.esc(T('messages.forwardedFrom', fn)) + '</div>';
    }
    var tick = mine ? '<span class="tick' + (m.read ? ' read' : '') + '" title="' + UI.attr(m.read ? T('messages.read') : T('messages.sent')) + '">' +
      UI.icon(m.read ? 'check-double' : 'check') + '</span>' : '';
    // a sticker is its own bubble: no background, no padding, just the picture
    if (m.sticker) {
      var stUrl = UI.safeUrl(m.stickerUrl || '');
      return '<div class="bubble-row' + (mine ? ' mine' : '') + '" data-id="' + m.id + '">' + UI.avatar(u, 26) +
        '<div class="bubble sticker-bubble">' +
        (stUrl ? '<img class="msg-sticker" src="' + UI.attr(stUrl) + '" alt="' + UI.attr(m.sticker) + '" loading="lazy">' : '') +
        quote +
        '<div class="msg-foot"><span class="time">' + UI.formatTime(m.created) + '</span>' + tick +
        (m.pinned ? '<span class="msg-pin" title="' + UI.attr(T('messages.pinned')) + '">' + UI.icon('thumbtack') + '</span>' : '') +
        '<button type="button" class="msg-act msg-reply" data-id="' + m.id + '" title="' + UI.attr(T('messages.reply')) + '">' + UI.icon('reply') + '</button>' +
        '<button type="button" class="msg-act msg-forward" data-id="' + m.id + '" title="' + UI.attr(T('messages.forward')) + '">' + UI.icon('share') + '</button>' +
        (mine && m.canRevoke ? '<button type="button" class="msg-act msg-revoke" data-id="' + m.id + '" title="' + UI.attr(T('messages.revoke')) + '">' + UI.icon('ban') + '</button>' : '') +
        (mine ? '<button type="button" class="msg-act msg-del" data-id="' + m.id + '" title="' + UI.attr(T('messages.deleteForMe')) + '">' + UI.icon('xmark') + '</button>' : '') +
        '</div></div></div>';
    }
    return '<div class="bubble-row' + (mine ? ' mine' : '') + '" data-id="' + m.id + '">' + UI.avatar(u, 26) +
      '<div class="bubble">' + fwd + quote +
      media +
      (voice ? '<div class="msg-voice">' + UI.icon('microphone') +
        '<audio controls preload="metadata" src="' + UI.attr(voice) + '"></audio>' +
        (m.audioSec ? '<span class="msg-voice-sec">' + fmtSec(m.audioSec) + '</span>' : '') + '</div>' : '') +
      fileCardHtml(m) +
      (m.body ? '<div class="msg-text">' + msgBodyHtml(m.body) + '</div>' : '') +
      reactionChips(m) +
      '<div class="msg-foot"><span class="time">' + UI.formatTime(m.created) + '</span>' + tick +
      (m.pinned ? '<span class="msg-pin" title="' + UI.attr(T('messages.pinned')) + '">' + UI.icon('thumbtack') + '</span>' : '') +
      '<button type="button" class="msg-act msg-react" data-id="' + m.id + '" title="' + UI.attr(T('messages.react')) + '">' + UI.icon('face-smile') + '</button>' +
      '<button type="button" class="msg-act msg-forward" data-id="' + m.id + '" title="' + UI.attr(T('messages.forward')) + '">' + UI.icon('share') + '</button>' +
      '<button type="button" class="msg-act msg-reply" data-id="' + m.id + '" title="' + UI.attr(T('messages.reply')) + '">' + UI.icon('reply') + '</button>' +
      '<button type="button" class="msg-act msg-pin-btn' + (m.pinned ? ' active' : '') + '" data-id="' + m.id + '" data-on="' + (m.pinned ? '1' : '0') + '" title="' + UI.attr(T(m.pinned ? 'messages.unpin' : 'messages.pin')) + '">' + UI.icon('thumbtack') + '</button>' +
      (mine && m.canRevoke ? '<button type="button" class="msg-act msg-revoke" data-id="' + m.id + '" title="' + UI.attr(T('messages.revoke')) + '">' + UI.icon('ban') + '</button>' : '') +
      (mine ? '<button type="button" class="msg-act msg-del" data-id="' + m.id + '" title="' + UI.attr(T('messages.deleteForMe')) + '">' + UI.icon('xmark') + '</button>' : '') +
      '</div></div></div>';
  }

  var REACTIONS = ['❤️', '👍', '👎', '😂', '😀', '😮', '😢', '🔥'];

  function reactionChips(m) {
    var list = m.reactions || [];
    if (!list.length) return '';
    var html = '<div class="msg-reactions">';
    for (var i = 0; i < list.length; i++) {
      var r = list[i];
      html += '<button type="button" class="reaction-chip' + (r.mine ? ' mine' : '') +
        '" data-id="' + m.id + '" data-emoji="' + UI.attr(r.emoji) + '" title="' + UI.attr(T('messages.reactCount', r.count)) + '">' +
        '<span class="re-emoji">' + UI.esc(r.emoji) + '</span><b>' + r.count + '</b></button>';
    }
    return html + '</div>';
  }

  function closeReactionPicker() {
    var pop = document.getElementById('react-pop');
    if (pop && pop.parentNode) pop.parentNode.removeChild(pop);
    if (reactionOutside) {
      document.removeEventListener('mousedown', reactionOutside, true);
      reactionOutside = null;
    }
  }

  var reactionOutside = null;

  function openReactionPicker(anchor, messageId) {
    closeReactionPicker();
    var pop = document.createElement('div');
    pop.className = 'react-pop';
    pop.id = 'react-pop';
    var html = '';
    for (var i = 0; i < REACTIONS.length; i++) {
      html += '<button type="button" class="react-item" data-emoji="' + UI.attr(REACTIONS[i]) + '">' + UI.esc(REACTIONS[i]) + '</button>';
    }
    pop.innerHTML = html;
    document.body.appendChild(pop);

    var rect = anchor.getBoundingClientRect();
    var width = pop.offsetWidth || 300;
    var left = Math.max(8, Math.min(window.innerWidth - width - 8, rect.left - width / 2 + 12));
    var top = rect.top - (pop.offsetHeight || 40) - 6;
    if (top < 8) top = rect.bottom + 6;
    pop.style.left = Math.round(left) + 'px';
    pop.style.top = Math.round(top) + 'px';

    var items = pop.querySelectorAll('.react-item');
    for (var k = 0; k < items.length; k++) {
      items[k].addEventListener('click', function () {
        var emoji = this.getAttribute('data-emoji');
        closeReactionPicker();
        sendReaction(messageId, emoji);
      });
    }

    reactionOutside = function (e) {
      if (pop.parentNode && !pop.contains(e.target)) closeReactionPicker();
    };
    setTimeout(function () { if (reactionOutside) document.addEventListener('mousedown', reactionOutside, true); }, 0);
  }

  function sendReaction(messageId, emoji) {
    Api.request('POST', '/api/messages/react', { id: Number(messageId), emoji: emoji }, function (err, data) {
      if (err) { UI.toast(Api.errorText(err), 'err'); return; }
      var row = document.querySelector('.bubble-row[data-id="' + messageId + '"]');
      if (!row || !data.message) return;
      var tmp = document.createElement('div');
      tmp.innerHTML = bubbleHtml(data.message, state.im.other || {});
      var fresh = tmp.firstChild;
      row.parentNode.replaceChild(fresh, row);
      bindBubbles(fresh.parentNode);
      SoundFX.play('click');
    });
  }

  views.im = function (main, r) {
    var withId = Number(r.parts[1] || 0);
    if (window.TransferUI) TransferUI.detach();
    if (state.im.timer) { clearInterval(state.im.timer); state.im.timer = null; }
    if (state.im.stopRec) { try { state.im.stopRec(); } catch (e) { } state.im.stopRec = null; }
    state.im.withId = withId;
    state.im.last = 0;
    state.im.replyTo = 0;
    state.im.image = '';
    state.im.typingSent = 0;
    // messages waiting for their hour in this conversation, so the strip above
    // the composer can be painted before the first fetch comes back
    state.im.scheduled = [];
    state.im.schedFresh = 0;
    main.innerHTML = '<div class="card"><div class="card-b center" style="padding:26px">' + UI.spinner() + '</div></div>';
    Api.request('GET', '/api/messages/threads', null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var threads = data.threads || [];
      var html = '<div class="card"><div class="card-h">' + UI.icon('envelope') + ' ' + T('messages.title') +
        '<span class="right"><a href="#/people">' + UI.icon('user-plus') + ' ' + T('profile.message') + '</a></span></div>';
      html += '<div class="msg-layout"><div class="threads" id="threads">' +
        '<form class="thread-search" id="thread-search">' + UI.icon('magnifying-glass') +
        '<input type="search" id="thread-q" placeholder="' + UI.attr(T('messages.searchPlaceholder')) + '" autocomplete="off">' +
        '</form><div id="thread-list">';
      if (!threads.length) html += '<div class="empty" style="padding:24px 10px">' + UI.icon('inbox') + '<b>' + T('messages.noThreads') + '</b></div>';
      for (var i = 0; i < threads.length; i++) html += threadHtml(threads[i], withId);
      html += '</div></div><div class="chat" id="chat">';
      if (!withId) html += '<div class="chat-empty">' + UI.icon('comments') + ' ' + T('messages.select') + '</div>';
      else html += '<div class="chat-empty">' + UI.spinner() + '</div>';
      html += '</div></div></div>';
      main.innerHTML = html;
      bindThreads(main);
      bindThreadSearch();
      if (withId) loadConversation(withId, false);
      // cheap safety net; the live loop does the real work
      state.im.timer = setInterval(function () {
        if (App.state.route !== 'im' || !state.im.withId) return;
        if (document.hidden) return;
        if (!(state.site && state.site.liveNotifications)) loadConversation(state.im.withId, true);
        refreshThreads();
      }, 8000);
    });
  };

  function bindThreads(scope) {
    var ts = (scope || document).querySelectorAll('.thread');
    for (var j = 0; j < ts.length; j++) {
      if (ts[j].getAttribute('data-bound')) continue;
      ts[j].setAttribute('data-bound', '1');
      ts[j].addEventListener('click', function () { App.go('#/im/' + this.getAttribute('data-user')); });
    }
  }

  function threadHtml(t, activeId) {
    var o = t.other || {};
    var last = t.last || {};
    var preview = t.typing ? T('messages.typingShort') : msgPreview(last);
    var icon = !last.body && last.sticker ? UI.icon('icons') + ' ' : (!last.body && last.image ? UI.icon('image') + ' ' : '');
    // an unsent draft is more useful in the list than the last delivered message
    var draft = getDraft(o.id);
    if (draft && !t.typing) {
      preview = T('messages.draftPrefix') + ' ' + draft.replace(/\s+/g, ' ').slice(0, 50);
      icon = UI.icon('file-pen') + ' ';
    }
    return '<div class="thread' + (Number(activeId) === Number(o.id) ? ' active' : '') + '" data-user="' + o.id + '">' +
      UI.avatar(o, 34) + '<div class="thread-main"><div class="name">' + UI.esc(o.displayName) + '</div>' +
      '<div class="last' + (t.typing ? ' typing' : (draft ? ' has-draft' : '')) + '">' + icon + UI.esc(preview) + '</div></div>' +
      '<div class="thread-side"><span class="thread-time">' + (last.created ? UI.timeAgo(last.created) : '') + '</span>' +
      (t.unread ? '<span class="unread">' + (t.unread > 99 ? '99+' : t.unread) + '</span>' : '') + '</div></div>';
  }

  function chatComposerHtml() {
    // One "attach" button opens a menu with everything that is not a smiley:
    // photo, file, voice and the peer transfer. The composer row stays three
    // controls wide, which is what makes it usable on a phone.
    return '<form class="chat-form" id="chat-form">' +
      '<div class="chat-reply hidden" id="chat-reply"><div class="chat-reply-body"><b id="chat-reply-name"></b><span id="chat-reply-text"></span></div>' +
      '<button type="button" class="icon-btn" id="chat-reply-x">' + UI.icon('xmark') + '</button></div>' +
      '<div class="chat-attach hidden" id="chat-attach"><img id="chat-attach-img" alt="">' +
      '<button type="button" class="icon-btn" id="chat-attach-x">' + UI.icon('xmark') + '</button></div>' +
      '<div class="chat-file hidden" id="chat-file-preview"><div class="chat-file-main">' + UI.icon('file') +
      '<div class="chat-file-meta"><b id="chat-file-name"></b><span id="chat-file-size"></span></div></div>' +
      '<button type="button" class="icon-btn" id="chat-file-x">' + UI.icon('xmark') + '</button></div>' +
      '<div class="chat-voice hidden" id="chat-voice"><div class="chat-voice-main">' + UI.icon('microphone') +
      '<audio id="chat-voice-audio" controls preload="metadata"></audio><span id="chat-voice-sec"></span></div>' +
      '<button type="button" class="icon-btn" id="chat-voice-x">' + UI.icon('xmark') + '</button></div>' +
      '<div class="chat-rec hidden" id="chat-rec"><span class="rec-dot"></span>' +
      '<span class="rec-time" id="chat-rec-time">0:00</span>' +
      '<span class="rec-hint">' + T('messages.recording') + '</span>' +
      '<button type="button" class="btn btn-sm btn-danger" id="chat-rec-stop">' + UI.icon('stop') + ' ' + T('messages.stop') + '</button>' +
      '<button type="button" class="icon-btn" id="chat-rec-cancel">' + UI.icon('xmark') + '</button></div>' +
      // what this conversation has waiting for its hour, right above the row
      '<div class="chat-sched hidden" id="chat-sched"></div>' +
      // the "when" panel: a strip in the flow, not a floating menu, so it can
      // never cover the message being answered
      '<div class="chat-when hidden" id="chat-when">' +
      '<div class="chat-when-row">' + UI.icon('clock') +
      '<label for="chat-when-at">' + T('messages.scheduleFor') + '</label>' +
      '<input type="datetime-local" id="chat-when-at" autocomplete="off">' +
      '<button type="button" class="btn btn-sm btn-primary" id="chat-when-ok">' + T('messages.scheduleAction') + '</button>' +
      '<button type="button" class="icon-btn" id="chat-when-x" title="' + UI.attr(T('common.cancel')) + '">' + UI.icon('xmark') + '</button>' +
      '</div>' +
      '<div class="chat-when-hint" id="chat-when-hint"></div>' +
      '</div>' +
      '<div class="chat-row">' +
      '<button type="button" class="chat-btn" id="chat-attach-btn" title="' + UI.attr(T('messages.attachMenu')) + '" aria-haspopup="true" aria-expanded="false">' + UI.icon('paperclip') + '</button>' +
      '<input type="file" id="chat-file" class="hidden" accept="image/png,image/jpeg,image/gif,image/webp,video/mp4,video/webm,video/quicktime" multiple>' +
      '<input type="file" id="chat-doc" class="hidden">' +
      '<button type="button" class="chat-btn" id="chat-emoji-btn" title="' + UI.attr(T('messages.emoji')) + '">' + UI.icon('face-smile') + '</button>' +
      '<textarea id="chat-text" rows="1" maxlength="' + (state.site.maxMessageLength || 4000) + '" placeholder="' + UI.attr(T('messages.placeholder')) + '"></textarea>' +
      // the clock sits on the shoulder of the send button (see the CSS): the row
      // has to stay three controls wide, which is what makes it fit a phone
      '<span class="chat-send-slot">' +
      '<button type="button" class="chat-clock" id="chat-clock" title="' + UI.attr(T('messages.schedule')) + '">' + UI.icon('clock') + '</button>' +
      '<button class="chat-send" type="submit" id="chat-send" title="' + UI.attr(T('common.send')) + '">' + UI.icon('paper-plane') + '</button>' +
      '</span>' +
      '</div>' +
      '<div class="attach-menu hidden" id="chat-attach-menu">' +
      '<button type="button" class="attach-item" id="chat-file-btn">' + UI.icon('image') + ' <span>' + T('messages.attachPhoto') + '</span></button>' +
      '<button type="button" class="attach-item" id="chat-doc-btn">' + UI.icon('paperclip') + ' <span>' + T('messages.attachFile') + '</span></button>' +
      '<button type="button" class="attach-item" id="chat-mic-btn">' + UI.icon('microphone') + ' <span>' + T('messages.record') + '</span></button>' +
      '<div class="attach-sep"></div>' +
      '<div class="attach-xfer" id="xfer-slot">' + (window.TransferUI ? TransferUI.panelHtml() : '') + '</div>' +
      '</div>' +
      // one picker, two pages: emoji and stickers behind a single switch
      '<div class="emoji-pop hidden" id="chat-emoji">' +
      '<div class="picker-tabs">' +
      '<button type="button" class="picker-tab active" data-picker="emoji">' + UI.icon('face-smile') + ' ' + T('messages.emoji') + '</button>' +
      (state.site.stickersEnabled !== false
        ? '<button type="button" class="picker-tab" data-picker="stickers">' + UI.icon('icons') + ' ' + T('messages.stickers') + '</button>'
        : '') +
      '</div>' +
      '<div class="picker-page" data-page="emoji"></div>' +
      '<div class="picker-page hidden" data-page="stickers"></div>' +
      '</div>' +
      '</form>';
  }

  function loadConversation(withId, silent) {
    Api.request('GET', '/api/messages?with=' + withId + '&limit=60', null, function (err, data) {
      if (err) { if (!silent) UI.toast(Api.errorText(err), 'err'); return; }
      if (data && typeof data.unreadMessages === 'number') App.setBadge('badge-msg', data.unreadMessages);
      var chat = document.getElementById('chat');
      if (!chat) return;
      var other = data.other || {};
      var messages = data.messages || [];
      var lastId = messages.length ? messages[messages.length - 1].id : 0;
      // A revoke or a pin changes a message that already exists, so the last id
      // stays the same and the old guard would swallow the refresh.
      var revNow = Number(data.rev || 0);
      var sameRev = Number(state.im.rev || 0) === revNow;
      if (silent && sameRev && chat.getAttribute('data-last') === String(lastId) &&
          document.getElementById('chat-form')) return;

      var oldText = document.getElementById('chat-text');
      var typed = oldText ? oldText.value : '';
      var hadFocus = oldText && document.activeElement === oldText;
      // the transfer code box lives outside the composer, and a chat refresh
      // would otherwise steal the caret out of it mid-typing
      var oldCode = document.getElementById('xfer-code-input');
      var codeFocused = !!oldCode && document.activeElement === oldCode;
      var codeTyped = oldCode ? oldCode.value : '';
      var codeCaret = oldCode ? oldCode.selectionStart : 0;
      var oldBody = document.getElementById('chat-body');
      var atBottom = true;
      if (oldBody) atBottom = (oldBody.scrollHeight - oldBody.scrollTop - oldBody.clientHeight) < 60;

      // tell the transfer panel which conversation it is being built for
      if (window.TransferUI) TransferUI.setPeer(withId);

      var body = '<div class="chat-head">' + UI.avatar(other, 34) +
        '<div class="chat-head-main"><div class="name">' + UI.esc(other.displayName) + ' ' + UI.vipBadge(other) + '</div>' +
        '<div class="tiny muted" id="chat-presence">' + (other.online ? T('profile.online') : '@' + UI.esc(other.username)) + '</div>' +
        '<div class="tiny muted chat-read hidden" id="chat-read"></div></div>' +
        '<button class="btn btn-sm" id="chat-search-btn" title="' + UI.attr(T('messages.searchInChat')) + '">' + UI.icon('magnifying-glass') + '</button>' +
        '<button class="btn btn-sm" id="chat-call-audio" title="' + UI.attr(T('calls.audioCall')) + '">' + UI.icon('phone') + '</button>' +
        '<button class="btn btn-sm" id="chat-call-video" title="' + UI.attr(T('calls.videoCall')) + '">' + UI.icon('video') + '</button>' +
        '<a class="btn btn-sm right" href="#/profile/' + other.id + '">' + T('nav.profile') + '</a></div>';
      // the in-chat search bar: hidden until asked for, and it does not push the
      // conversation down because it replaces the pinned bar while open
      body += '<div class="chat-search hidden" id="chat-search">' +
        '<form class="chat-search-form" id="chat-search-form">' + UI.icon('magnifying-glass') +
        '<input type="search" id="chat-search-q" placeholder="' + UI.attr(T('messages.searchInChatHint')) + '" autocomplete="off">' +
        '<button type="submit" class="btn btn-xs btn-primary">' + T('common.search') + '</button>' +
        '<button type="button" class="icon-btn" id="chat-search-x" title="' + UI.attr(T('common.cancel')) + '">' + UI.icon('xmark') + '</button>' +
        '</form><div class="chat-search-results" id="chat-search-results"></div></div>';
      body += '<div class="chat-body" id="chat-body">';
      if (data.hasMore) body += '<div class="center" style="padding:6px"><button type="button" class="btn btn-xs" id="chat-older">' + T('messages.loadOlder') + '</button></div>';
      // pinned bar: a short list, newest pin last, so it reads like a list
      var pinnedList = data.pinned || [];
      if (pinnedList.length) {
        body += '<div class="chat-pinned" id="chat-pinned">';
        for (var pi = 0; pi < pinnedList.length; pi++) {
          var pm = pinnedList[pi];
          var ptext = String(pm.body || '').replace(/\s+/g, ' ').slice(0, 90);
          if (!ptext) ptext = pm.image ? T('messages.photo') : T('messages.attachment');
          body += '<div class="chat-pin-row" data-id="' + pm.id + '" title="' + UI.attr(T('messages.jumpTo')) + '">' +
            UI.icon('thumbtack') + '<b>' + UI.esc(pm.mine ? T('common.you') : (other.displayName || other.username)) + '</b>' +
            '<span>' + UI.esc(ptext) + '</span>' +
            '<button type="button" class="icon-btn msg-pin-btn" data-id="' + pm.id + '" data-on="1" title="' +
            UI.attr(T('messages.unpin')) + '">' + UI.icon('xmark') + '</button></div>';
        }
        body += '</div>';
      }
      if (!messages.length) body += '<div class="chat-empty">' + T('messages.empty') + '</div>';
      var lastDay = '';
      var unreadFrom = Number(data.unreadFrom || 0);
      var dividerShown = false;
      for (var i = 0; i < messages.length; i++) {
        var day = dayLabel(messages[i].created);
        if (day && day !== lastDay) { body += '<div class="chat-day">' + UI.esc(day) + '</div>'; lastDay = day; }
        if (!dividerShown && unreadFrom > 0 && messages[i].id >= unreadFrom) {
          body += '<div class="chat-unread">' + T('messages.unreadDivider') + '</div>';
          dividerShown = true;
        }
        body += bubbleHtml(messages[i], other);
      }
      body += '</div>';
      body += chatComposerHtml();
      chat.innerHTML = body;
      chat.setAttribute('data-last', lastId);
      state.im.last = lastId;
      // the other end of the window: "load older" pages back from here
      state.im.oldest = messages.length ? messages[0].id : 0;
      state.im.rev = data.rev || 0;
      state.im.other = other;
      // the strip above the composer comes with the conversation, so it is never
      // one poll behind
      state.im.scheduled = data.scheduled || [];
      state.im.schedFresh = 0;

      // clicking a pinned row jumps to that message
      var pinRows = chat.querySelectorAll('.chat-pin-row');
      for (var pr = 0; pr < pinRows.length; pr++) {
        pinRows[pr].addEventListener('click', function (e) {
          if (e.target && e.target.className && String(e.target.className).indexOf('msg-pin-btn') >= 0) return;
          var id = this.getAttribute('data-id');
          var row = chat.querySelector('.bubble-row[data-id="' + id + '"]');
          if (row && row.scrollIntoView) {
            try { row.scrollIntoView({ block: 'center', behavior: 'smooth' }); } catch (er) { }
            row.className += ' flash';
            setTimeout(function () { row.className = row.className.replace(/\s*flash\b/g, ''); }, 1600);
          }
        });
      }

      var newBody = document.getElementById('chat-body');
      if (newBody && (atBottom || !silent)) newBody.scrollTop = newBody.scrollHeight;
      // with unread messages, land on the divider instead of the very bottom
      if (newBody && !silent && unreadFrom > 0) {
        var div = newBody.querySelector('.chat-unread');
        if (div) {
          var top = div.offsetTop - 24;
          newBody.scrollTop = top > 0 ? top : 0;
        }
      }
      var newText = document.getElementById('chat-text');
      if (newText && typed) newText.value = typed;
      if (newText && hadFocus) { try { newText.focus(); } catch (e) { } }
      if (newText) autoGrow(newText);

      var newCode = document.getElementById('xfer-code-input');
      if (newCode && codeTyped) newCode.value = codeTyped;
      if (newCode && codeFocused) {
        try { newCode.focus(); newCode.setSelectionRange(codeCaret, codeCaret); } catch (e) { }
      }

      bindChat(withId, other);
      var ca = document.getElementById('chat-call-audio');
      if (ca) ca.addEventListener('click', function () { CallUI.start(withId, false); });
      var cv = document.getElementById('chat-call-video');
      if (cv) cv.addEventListener('click', function () { CallUI.start(withId, true); });
      bindChatSearch(withId, other);
      if (!silent) refreshThreads();
      startMessageLoop(withId);
    });
  }

  /// <summary>
  /// Search inside one conversation. The global search already finds a message
  /// anywhere, but "where did she send that address?" is a question about *this*
  /// thread, and jumping to the hit matters more than finding it. A hit outside the
  /// loaded window reloads the thread ending at that message, so the jump always
  /// lands on something.
  /// </summary>
  function bindChatSearch(withId, other) {
    var btn = document.getElementById('chat-search-btn');
    var bar = document.getElementById('chat-search');
    var form = document.getElementById('chat-search-form');
    var input = document.getElementById('chat-search-q');
    var results = document.getElementById('chat-search-results');
    var closeBtn = document.getElementById('chat-search-x');
    if (!btn || !bar || !form || !input || !results) return;

    function hide() {
      bar.className = 'chat-search hidden';
      results.innerHTML = '';
      input.value = '';
    }

    btn.addEventListener('click', function () {
      var open = bar.className.indexOf('hidden') < 0;
      if (open) { hide(); return; }
      bar.className = 'chat-search';
      try { input.focus(); } catch (e) { }
    });
    if (closeBtn) closeBtn.addEventListener('click', hide);

    form.addEventListener('submit', function (e) {
      e.preventDefault();
      var q = input.value.trim();
      if (q.length < 2) { results.innerHTML = '<div class="tiny muted" style="padding:8px">' + T('messages.searchTooShort') + '</div>'; return; }
      results.innerHTML = '<div class="center" style="padding:10px">' + UI.spinner() + '</div>';
      Api.request('GET', '/api/messages/search?q=' + encodeURIComponent(q) +
        '&with=' + withId + '&limit=40', null, function (err, data) {
        if (err) { results.innerHTML = '<div class="alert err" style="margin:8px">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
        var hits = (data && data.results) || [];
        if (!hits.length) {
          results.innerHTML = '<div class="tiny muted" style="padding:8px">' + T('messages.searchNoHits') + '</div>';
          return;
        }
        var h = '';
        for (var i = 0; i < hits.length; i++) {
          var m = hits[i].message || hits[i];
          var mine = !!m.mine;
          var text = String(m.body || '').replace(/\s+/g, ' ').trim();
          if (!text) text = m.image ? T('messages.photo') : m.audio ? T('messages.voice') : T('messages.attachment');
          h += '<button type="button" class="chat-hit" data-id="' + m.id + '">' +
            '<span class="chat-hit-who">' + UI.esc(mine ? T('common.you') : (other.displayName || other.username)) + '</span>' +
            '<span class="chat-hit-text">' + UI.esc(text.slice(0, 120)) + '</span>' +
            '<span class="chat-hit-when">' + UI.formatDate(m.created, true) + '</span></button>';
        }
        results.innerHTML = h;
        var rows = results.querySelectorAll('.chat-hit');
        for (var r = 0; r < rows.length; r++) {
          rows[r].addEventListener('click', function () {
            jumpToMessage(Number(this.getAttribute('data-id')), withId, other);
            hide();
          });
        }
      });
    });
  }

  /// <summary>
  /// Scrolls to a message and flashes it. If the message is older than the loaded
  /// window the thread pages backwards until it appears, because a search hit that
  /// cannot be shown is worse than no search at all.
  /// </summary>
  function jumpToMessage(id, withId, other) {
    var body = document.getElementById('chat-body');
    if (!body || !id) return;

    function land(row) {
      try { row.scrollIntoView({ block: 'center', behavior: 'smooth' }); } catch (e) { }
      flashRow(row);
    }

    var row = body.querySelector('.bubble-row[data-id="' + id + '"]');
    if (row) { land(row); return; }

    // Walk back through the history using the same "older" button a reader would
    // use, with a cap so a missing id cannot spin forever.
    var tries = 0;
    function step() {
      var older = document.getElementById('chat-older');
      var b = document.getElementById('chat-body');
      var r = b ? b.querySelector('.bubble-row[data-id="' + id + '"]') : null;
      if (r) { land(r); return; }
      if (!older || tries >= 12) { UI.toast(T('messages.jumpFailed'), 'info'); return; }
      tries++;
      older.click();
      setTimeout(step, 450);
    }
    step();
  }

  function flashRow(row) {
    row.className += ' flash';
    setTimeout(function () { row.className = row.className.replace(/\s*flash\b/g, ''); }, 1800);
  }

  function autoGrow(ta) {
    ta.style.height = 'auto';
    ta.style.height = Math.min(140, ta.scrollHeight) + 'px';
  }

  function bindChat(withId, other) {
    var form = document.getElementById('chat-form');
    if (!form) return;
    if (window.TransferUI) TransferUI.attach(withId);
    var ta = document.getElementById('chat-text');
    var file = document.getElementById('chat-file');
    var doc = document.getElementById('chat-doc');
    var docPreview = document.getElementById('chat-file-preview');
    var docName = document.getElementById('chat-file-name');
    var docSize = document.getElementById('chat-file-size');
    var attach = document.getElementById('chat-attach');
    var attachImg = document.getElementById('chat-attach-img');
    var emojiPop = document.getElementById('chat-emoji');
    var replyBar = document.getElementById('chat-reply');
    var replyName = document.getElementById('chat-reply-name');
    var replyText = document.getElementById('chat-reply-text');
    var sendBtn = document.getElementById('chat-send');
    // the sticker page of the picker is filled once per conversation
    var stickersLoaded = false;
    // the catalogue's own metadata (caps, whether the viewer may create packs)
    var stickerMeta = {};
    state.im.image = '';
    state.im.album = [];

    // ---- draft: restore what was typed, and keep it while typing
    if (ta) {
      if (!ta.value) {
        var kept = getDraft(withId);
        if (kept) { ta.value = kept; autoGrow(ta); }
      }
      var draftTimer = null;
      ta.addEventListener('input', function () {
        if (draftTimer) clearTimeout(draftTimer);
        draftTimer = setTimeout(function () { setDraft(withId, ta.value); }, 400);
      });
    }

    // older messages
    // `before` must be the OLDEST id on screen, not the newest: using the newest
    // re-fetched the page that was already rendered and prepended it again, so
    // "load older" duplicated the visible messages instead of going further back.
    var older = document.getElementById('chat-older');
    if (older) older.addEventListener('click', function () {
      var body = document.getElementById('chat-body');
      if (!body || !state.im.oldest) return;
      older.disabled = true;
      Api.request('GET', '/api/messages?with=' + withId + '&limit=40&before=' + state.im.oldest, null, function (e2, d2) {
        if (e2) { older.disabled = false; UI.toast(Api.errorText(e2), 'err'); return; }
        var older2 = (d2.messages || []).slice().reverse();
        var html = '';
        var added = 0;
        for (var i = 0; i < older2.length; i++) {
          // a late page can overlap one already on screen; skip those
          if (body.querySelector('.bubble-row[data-id="' + older2[i].id + '"]')) continue;
          html += bubbleHtml(older2[i], other);
          added++;
        }
        if (older2.length) state.im.oldest = older2[0].id;
        var keep = body.scrollHeight;
        if (html) body.insertAdjacentHTML('afterbegin', html);
        body.scrollTop = body.scrollHeight - keep;
        older.disabled = false;
        if (!d2.hasMore && older.parentNode) older.parentNode.removeChild(older);
        bindBubbles(body);
      });
    });

    // ---------------------------------------------------- one picker, two pages
    var emojiPage = emojiPop.querySelector('[data-page="emoji"]');
    var stickerPage = emojiPop.querySelector('[data-page="stickers"]');
    var emojiHtml = '';
    for (var i = 0; i < EMOJI.length; i++) {
      emojiHtml += '<button type="button" class="emoji-item" data-emoji="' + EMOJI[i] + '">' + EMOJI[i] + '</button>';
    }
    if (emojiPage) emojiPage.innerHTML = '<div class="emoji-grid">' + emojiHtml + '</div>';

    var pickerTabs = emojiPop.querySelectorAll('.picker-tab');
    for (var pt = 0; pt < pickerTabs.length; pt++) {
      pickerTabs[pt].addEventListener('click', function (e) {
        e.stopPropagation();
        var page = this.getAttribute('data-picker');
        for (var a = 0; a < pickerTabs.length; a++)
          pickerTabs[a].className = 'picker-tab' + (pickerTabs[a].getAttribute('data-picker') === page ? ' active' : '');
        if (emojiPage) emojiPage.className = 'picker-page' + (page === 'emoji' ? '' : ' hidden');
        if (stickerPage) stickerPage.className = 'picker-page' + (page === 'stickers' ? '' : ' hidden');
        if (page === 'stickers' && !stickersLoaded) loadStickers();
      });
    }

    document.getElementById('chat-emoji-btn').addEventListener('click', function (e) {
      e.stopPropagation();
      var open = emojiPop.className.indexOf('hidden') < 0;
      emojiPop.className = open ? 'emoji-pop hidden' : 'emoji-pop';
      if (!open) closeAttachMenu();
    });
    var items = emojiPop.querySelectorAll('.emoji-item');
    for (var k = 0; k < items.length; k++) {
      items[k].addEventListener('mousedown', function (e) {
        e.preventDefault();
        insertAtCursor(ta, this.getAttribute('data-emoji'));
        emojiPop.className = 'emoji-pop hidden';
      });
    }

    // ------------------------------------------------------- the attach menu
    var attachBtn = document.getElementById('chat-attach-btn');
    var attachMenu = document.getElementById('chat-attach-menu');

    function closeAttachMenu() {
      if (!attachMenu) return;
      attachMenu.className = 'attach-menu hidden';
      if (attachBtn) attachBtn.setAttribute('aria-expanded', 'false');
    }

    function openAttachMenu() {
      if (!attachMenu) return;
      attachMenu.className = 'attach-menu';
      if (attachBtn) attachBtn.setAttribute('aria-expanded', 'true');
      emojiPop.className = 'emoji-pop hidden';
    }

    if (attachBtn) attachBtn.addEventListener('click', function (e) {
      e.stopPropagation();
      var open = attachMenu.className.indexOf('hidden') < 0;
      if (open) closeAttachMenu(); else openAttachMenu();
    });
    // the click-outside handler for this menu lives at module scope (see the top of
    // the file): binding it here meant one leaked document listener per conversation

    // attachments: pictures (one or an album of up to 6) or a single short clip
    document.getElementById('chat-file-btn').addEventListener('click', function () {
      closeAttachMenu();
      file.click();
    });

    /// One picture, staged in the composer. Shared by the file picker and by a
    /// paste, so a screenshot behaves exactly like a chosen file.
    function stageImage(f) {
      var limit = (state.site.maxMessageImageKB || 2048) * 1024;
      if (f.size > limit) {
        UI.toast(T('messages.imageTooBig', state.site.maxMessageImageKB || 2048), 'err');
        return;
      }
      UI.fileToDataUrl(f, limit, function (err, dataUrl) {
        if (err) {
          UI.toast(err === 'bad-type' ? T('messages.imageType') : T('messages.imageTooBig', state.site.maxMessageImageKB || 2048), 'err');
          return;
        }
        state.im.clip = '';
        state.im.album = [dataUrl];
        attach.innerHTML = '<img id="chat-attach-img" alt="">' +
          '<button type="button" class="icon-btn" id="chat-attach-x">' + UI.icon('xmark') + '</button>';
        attach.className = 'chat-attach';
        var img = document.getElementById('chat-attach-img');
        if (img) img.src = dataUrl;
        var x = document.getElementById('chat-attach-x');
        if (x) x.addEventListener('click', clearAttachment);
        ta.focus();
      });
    }

    // Paste a screenshot straight into the message. Text pastes normally; only an
    // image in the clipboard is intercepted, so nothing about typing changes.
    ta.addEventListener('paste', function (e) {
      var f = UI.pastedImage(e);
      if (!f) return;
      e.preventDefault();
      stageImage(f);
    });

    file.addEventListener('change', function () {
      var files = file.files ? Array.prototype.slice.call(file.files) : [];
      if (!files.length) return;

      // a clip is its own kind of message, so it travels alone
      if (/^video\//.test(files[0].type)) {
        var clipLimit = (state.site.maxMessageVideoKB || 10240) * 1024;
        if (files[0].size > clipLimit) {
          UI.toast(T('messages.videoTooBig', state.site.maxMessageVideoKB || 10240), 'err');
          file.value = '';
          return;
        }
        UI.fileToDataUrl(files[0], clipLimit, function (err, dataUrl) {
          if (err) { UI.toast(T('messages.videoTooBig', state.site.maxMessageVideoKB || 10240), 'err'); file.value = ''; return; }
          state.im.clip = dataUrl;
          state.im.album = [];
          attach.innerHTML = '<video src="' + UI.attr(dataUrl) + '" muted playsinline></video>' +
            '<button type="button" class="icon-btn" id="chat-attach-x">' + UI.icon('xmark') + '</button>';
          attach.className = 'chat-attach';
          var x = document.getElementById('chat-attach-x');
          if (x) x.addEventListener('click', clearAttachment);
          ta.focus();
        });
        return;
      }

      if (files.length > 6) files = files.slice(0, 6);
      var limit = (state.site.maxMessageImageKB || 2048) * 1024;
      var results = [];
      var failed = '';

      function next(i) {
        if (i >= files.length) {
          if (failed) {
            UI.toast(failed === 'too-large' ? T('messages.imageTooBig', state.site.maxMessageImageKB || 2048) : T('errors.generic'), 'err');
          }
          if (!results.length) { file.value = ''; return; }
          state.im.clip = '';
          state.im.album = results;
          attach.innerHTML = '<img id="chat-attach-img" alt="">' +
            '<button type="button" class="icon-btn" id="chat-attach-x">' + UI.icon('xmark') + '</button>';
          var img = document.getElementById('chat-attach-img');
          if (img) img.src = results[0];
          attach.className = 'chat-attach';
          var xx = document.getElementById('chat-attach-x');
          if (xx) xx.addEventListener('click', clearAttachment);
          ta.focus();
          return;
        }
        var f = files[i];
        if (f.size > limit) { failed = 'too-large'; next(i + 1); return; }
        UI.fileToDataUrl(f, limit, function (err, dataUrl) {
          if (err) { failed = 'too-large'; next(i + 1); return; }
          results.push(dataUrl);
          next(i + 1);
        });
      }
      next(0);
    });

    function clearAttachment() {
      state.im.image = '';
      state.im.album = [];
      state.im.clip = '';
      if (file) file.value = '';
      attach.className = 'chat-attach hidden';
      attach.innerHTML = '<img id="chat-attach-img" alt="">' +
        '<button type="button" class="icon-btn" id="chat-attach-x">' + UI.icon('xmark') + '</button>';
      var xx = document.getElementById('chat-attach-x');
      if (xx) xx.addEventListener('click', clearAttachment);
    }
    document.getElementById('chat-attach-x').addEventListener('click', clearAttachment);

    // generic files (documents, archives, audio and video that are not images)
    state.im.file = null;
    function clearDoc() {
      state.im.file = null;
      if (doc) doc.value = '';
      if (docPreview) docPreview.className = 'chat-file hidden';
    }
    var docBtn = document.getElementById('chat-doc-btn');
    if (docBtn && doc) docBtn.addEventListener('click', function () {
      closeAttachMenu();
      doc.click();
    });
    if (doc) doc.addEventListener('change', function () {
      var f = doc.files && doc.files[0];
      if (!f) return;
      // executables are refused before the upload, with a clear reason
      var blocked = /\.(exe|msi|bat|cmd|com|scr|pif|cpl|apk|appx|msix|jar|vbs|vbe|js|jse|ps1|sh|dll|sys|lnk|reg|hta|iso|img|dmg|pkg|deb|rpm)$/i;
      if (blocked.test(f.name)) {
        UI.toast(T('messages.fileBlocked', f.name), 'err');
        doc.value = '';
        return;
      }
      var limit = (state.site.maxFileKB || 4096) * 1024;
      if (f.size > limit) {
        UI.toast(T('messages.fileTooBig', state.site.maxFileKB || 4096), 'err');
        doc.value = '';
        return;
      }
      var reader = new FileReader();
      reader.onload = function () {
        state.im.file = { data: String(reader.result || ''), name: f.name, size: f.size };
        if (docName) docName.textContent = f.name;
        if (docSize) docSize.textContent = UI.bytes(f.size);
        if (docPreview) docPreview.className = 'chat-file';
        ta.focus();
      };
      reader.readAsDataURL(f);
    });
    var docX = document.getElementById('chat-file-x');
    if (docX) docX.addEventListener('click', clearDoc);

    // reply bar
    function clearReply() {
      state.im.replyTo = 0;
      replyBar.className = 'chat-reply hidden';
    }
    document.getElementById('chat-reply-x').addEventListener('click', clearReply);

    // ------------------------------------------------ scheduled messages
    // "Send this at 21:00 instead of now". The row is written to the server as
    // soon as it is confirmed; the dispatcher there sends it through the normal
    // path when the hour comes, so the other end sees an ordinary message. Text
    // only: a picture would need its file kept alive until then, and that is a
    // different feature with a different set of leaks.
    var schedStrip = document.getElementById('chat-sched');
    var whenPanel = document.getElementById('chat-when');
    var whenInput = document.getElementById('chat-when-at');
    var whenOk = document.getElementById('chat-when-ok');
    var whenX = document.getElementById('chat-when-x');
    var whenHint = document.getElementById('chat-when-hint');
    var clockBtn = document.getElementById('chat-clock');
    if (whenHint) whenHint.textContent = T('messages.scheduleHint', (state.site && state.site.scheduleMaxDays) || 30);

    function pad2(n) { return n < 10 ? '0' + n : String(n); }

    /// "21:00" today, "14.12 09:30" on another day: the strip is one line.
    function whenLabel(iso) {
      var d = new Date(iso);
      if (isNaN(d.getTime())) return '';
      var now = new Date();
      var same = d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth() &&
        d.getDate() === now.getDate();
      var hm = pad2(d.getHours()) + ':' + pad2(d.getMinutes());
      return same ? hm : pad2(d.getDate()) + '.' + pad2(d.getMonth() + 1) + ' ' + hm;
    }

    function whenInputValue(d) {
      return d.getFullYear() + '-' + pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) +
        'T' + pad2(d.getHours()) + ':' + pad2(d.getMinutes());
    }

    /// An hour from now, on the next five minutes: "later" usually means an hour,
    /// and a round minute is easier to confirm than 21:37.
    function defaultWhen() {
      var d = new Date(Date.now() + 3600 * 1000);
      d.setSeconds(0, 0);
      d.setMinutes(Math.ceil(d.getMinutes() / 5) * 5);
      return d;
    }

    function sortScheduled() {
      var list = (state.im.scheduled || []).slice();
      list.sort(function (a, b) { return String(a.sendAt) < String(b.sendAt) ? -1 : 1; });
      state.im.scheduled = list;
    }

    function renderScheduled() {
      if (!schedStrip) return;
      var list = state.im.scheduled || [];
      if (!list.length) {
        schedStrip.className = 'chat-sched hidden';
        schedStrip.innerHTML = '';
        return;
      }
      // The strip lives above the composer, so it may not grow into the message
      // list: three rows and a counter is as much as fits without pushing the
      // conversation around.
      var shown = list.length > 3 ? 3 : list.length;
      var html = '';
      for (var i = 0; i < shown; i++) {
        var s = list[i];
        var text = String(s.body || '').replace(/\s+/g, ' ').slice(0, 80);
        html += '<div class="chat-sched-row' + (s.id === state.im.schedFresh ? ' fresh' : '') +
          '" data-id="' + s.id + '">' + UI.icon('clock') +
          '<b>' + UI.esc(T('messages.scheduledFor', whenLabel(s.sendAt))) + '</b>' +
          '<span>' + UI.esc(text) + '</span>' +
          '<button type="button" class="icon-btn chat-sched-now" data-id="' + s.id + '" title="' +
          UI.attr(T('messages.scheduleNow')) + '">' + UI.icon('paper-plane') + '</button>' +
          '<button type="button" class="icon-btn chat-sched-x" data-id="' + s.id + '" title="' +
          UI.attr(T('messages.scheduleCancel')) + '">' + UI.icon('xmark') + '</button></div>';
      }
      if (list.length > shown) {
        html += '<div class="chat-sched-more">' + UI.esc(T('messages.scheduleMore', list.length - shown)) + '</div>';
      }
      schedStrip.className = 'chat-sched';
      schedStrip.innerHTML = html;
      var xs = schedStrip.querySelectorAll('.chat-sched-x');
      for (var k = 0; k < xs.length; k++) xs[k].addEventListener('click', function () {
        cancelScheduled(Number(this.getAttribute('data-id')));
      });
      var nows = schedStrip.querySelectorAll('.chat-sched-now');
      for (var n = 0; n < nows.length; n++) nows[n].addEventListener('click', function () {
        sendScheduledNow(Number(this.getAttribute('data-id')));
      });
    }

    function forgetScheduled(id) {
      var list = state.im.scheduled || [];
      var keep = [];
      for (var i = 0; i < list.length; i++) if (list[i].id !== id) keep.push(list[i]);
      state.im.scheduled = keep;
      if (state.im.schedFresh === id) state.im.schedFresh = 0;
      renderScheduled();
    }

    function cancelScheduled(id) {
      Api.request('POST', '/api/messages/schedule/cancel', { id: id }, function (err) {
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        // cancelling is not deleting: the text goes back into an empty composer,
        // because that is where the person left it
        var list = state.im.scheduled || [];
        for (var i = 0; i < list.length; i++) {
          if (list[i].id !== id) continue;
          if (ta && !ta.value.trim()) {
            ta.value = list[i].body || '';
            autoGrow(ta);
            setDraft(withId, ta.value);
          }
          break;
        }
        forgetScheduled(id);
        UI.toast(T('messages.scheduleCancelled'), 'info');
      });
    }

    function sendScheduledNow(id) {
      Api.request('POST', '/api/messages/schedule/now', { id: id }, function (err, data) {
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        forgetScheduled(id);
        appendMessages([data.message], other, true);
        SoundFX.play('message');
        refreshThreads();
      });
    }

    function toggleWhen(show) {
      if (!whenPanel) return;
      var open = whenPanel.className.indexOf('hidden') < 0;
      if (show === undefined) show = !open;
      if (!show) {
        whenPanel.className = 'chat-when hidden';
        if (clockBtn) clockBtn.className = 'chat-clock';
        return;
      }
      whenInput.value = whenInputValue(defaultWhen());
      whenPanel.className = 'chat-when';
      if (clockBtn) clockBtn.className = 'chat-clock on';
      closeAttachMenu();
      emojiPop.className = 'emoji-pop hidden';
      try { whenInput.focus(); } catch (e) { }
    }

    function scheduleDraft() {
      var text = ta ? ta.value.trim() : '';
      if (!text) { UI.toast(T('messages.scheduleEmpty'), 'err'); if (ta) ta.focus(); return; }
      // a waiting row is text and a quote; anything attached would silently stay
      // behind, and a message that arrives without the photo is worse than a no
      if ((state.im.album && state.im.album.length) || state.im.voice || state.im.file || state.im.clip) {
        UI.toast(T('messages.scheduleTextOnly'), 'err');
        return;
      }
      var when = new Date(whenInput.value);
      if (!whenInput.value || isNaN(when.getTime())) { UI.toast(T('messages.scheduleBadTime'), 'err'); return; }
      if (whenOk) whenOk.disabled = true;
      Api.request('POST', '/api/messages/schedule',
        { to: withId, body: text, sendAt: when.toISOString(), replyTo: state.im.replyTo || 0 },
        function (err, data) {
          if (whenOk) whenOk.disabled = false;
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          ta.value = '';
          autoGrow(ta);
          setDraft(withId, '');
          clearReply();
          toggleWhen(false);
          var row = data && data.message;
          if (!row) return;
          state.im.scheduled = (state.im.scheduled || []).concat([row]);
          sortScheduled();
          state.im.schedFresh = row.id;
          renderScheduled();
          UI.toast(T('messages.scheduleDone', whenLabel(row.sendAt)), 'ok');
          SoundFX.play('success');
        });
    }

    if (clockBtn) clockBtn.addEventListener('click', function (e) {
      e.stopPropagation();
      toggleWhen();
    });
    if (whenOk) whenOk.addEventListener('click', scheduleDraft);
    if (whenX) whenX.addEventListener('click', function () { toggleWhen(false); });
    if (whenInput) whenInput.addEventListener('keydown', function (e) {
      var key = e.keyCode || e.which;
      if (key === 13) { e.preventDefault(); scheduleDraft(); }
    });
    renderScheduled();

    // typing + enter to send
    ta.addEventListener('input', function () {
      autoGrow(ta);
      var now = Date.now();
      if (now - (state.im.typingSent || 0) > 3000) {
        state.im.typingSent = now;
        Api.request('POST', '/api/messages/typing', { to: withId }, function () { });
      }
    });
    ta.addEventListener('keydown', function (e) {
      var key = e.keyCode || e.which;
      if (key === 13 && !e.shiftKey) {
        e.preventDefault();
        submit();
      }
    });

    // ---------------------------------------------------------- voice notes
    var micBtn = document.getElementById('chat-mic-btn');
    var recRow = document.getElementById('chat-rec');
    var recTime = document.getElementById('chat-rec-time');
    var recStop = document.getElementById('chat-rec-stop');
    var recCancel = document.getElementById('chat-rec-cancel');
    var voiceRow = document.getElementById('chat-voice');
    var voiceAudio = document.getElementById('chat-voice-audio');
    var voiceSecEl = document.getElementById('chat-voice-sec');
    var rec = null;          // { recorder, stream, chunks, startedAt, timer, cancelled }
    state.im.voice = null;
    state.im.clip = '';

    function recSupported() {
      return !!(navigator.mediaDevices && navigator.mediaDevices.getUserMedia && window.MediaRecorder);
    }

    /// <summary>Tells the user why the mic is unavailable instead of "not supported".</summary>
    function recExplain() {
      var why = UI.mediaBlockedText ? UI.mediaBlockedText() : '';
      if (why) { UI.toast(why, 'err'); return; }
      if (!window.MediaRecorder) { UI.toast(T('messages.micNoRecorder'), 'err'); return; }
      UI.toast(T('messages.micUnsupported'), 'err');
    }

    function recStopTracks() {
      if (!rec || !rec.stream) return;
      var tracks = rec.stream.getTracks ? rec.stream.getTracks() : [];
      for (var i = 0; i < tracks.length; i++) { try { tracks[i].stop(); } catch (e) { } }
    }

    function recReset() {
      if (rec && rec.timer) clearInterval(rec.timer);
      recStopTracks();
      rec = null;
      if (recRow) recRow.className = 'chat-rec hidden';
      if (micBtn) micBtn.className = 'chat-btn';
      if (recTime) recTime.textContent = '0:00';
    }

    function clearVoice() {
      state.im.voice = null;
      if (voiceRow) voiceRow.className = 'chat-voice hidden';
      if (voiceAudio) voiceAudio.removeAttribute('src');
      if (voiceSecEl) voiceSecEl.textContent = '';
    }

    function showVoice(dataUrl, sec) {
      state.im.voice = { data: dataUrl, sec: sec };
      if (voiceAudio) voiceAudio.src = dataUrl;
      if (voiceSecEl) voiceSecEl.textContent = fmtSec(sec);
      if (voiceRow) voiceRow.className = 'chat-voice';
    }

    function pickMime() {
      var candidates = ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'];
      if (!window.MediaRecorder || !MediaRecorder.isTypeSupported) return '';
      for (var i = 0; i < candidates.length; i++) {
        try { if (MediaRecorder.isTypeSupported(candidates[i])) return candidates[i]; } catch (e) { }
      }
      return '';
    }

    if (micBtn) micBtn.addEventListener('click', function () {
      if (rec) return;
      if (!recSupported()) { recExplain(); return; }
      if (state.im.voice) clearVoice();
      closeAttachMenu();
      navigator.mediaDevices.getUserMedia({ audio: true }).then(function (stream) {
        var mime = pickMime();
        var recorder;
        try { recorder = mime ? new MediaRecorder(stream, { mimeType: mime }) : new MediaRecorder(stream); }
        catch (e) { recStopTracks(); UI.toast(T('messages.micFailed'), 'err'); return; }

        rec = { recorder: recorder, stream: stream, chunks: [], startedAt: Date.now(), timer: null, cancelled: false };
        recorder.ondataavailable = function (e) { if (e.data && e.data.size) rec.chunks.push(e.data); };
        recorder.onstop = function () {
          var seconds = Math.round((Date.now() - rec.startedAt) / 1000);
          var cancelled = rec.cancelled;
          var chunks = rec.chunks.slice();
          var type = recorder.mimeType || 'audio/webm';
          recReset();
          if (cancelled || !chunks.length) return;
          if (seconds > (state.site.maxVoiceSec || 300)) {
            UI.toast(T('messages.voiceTooLong', state.site.maxVoiceSec || 300), 'err');
            return;
          }
          var blob = new Blob(chunks, { type: type });
          if (blob.size > (state.site.maxVoiceKB || 4096) * 1024) {
            UI.toast(T('messages.voiceTooBig', state.site.maxVoiceKB || 4096), 'err');
            return;
          }
          var reader = new FileReader();
          reader.onload = function () {
            var dataUrl = String(reader.result || '');
            // normalize the mime so the server sniffs the container, not the codec
            dataUrl = dataUrl.replace(/^data:audio\/[^;,]*/, 'data:audio/webm');
            showVoice(dataUrl, Math.max(1, seconds));
          };
          reader.readAsDataURL(blob);
        };
        recorder.start();
        if (micBtn) micBtn.className = 'chat-btn rec';
        if (recRow) recRow.className = 'chat-rec';
        if (recTime) recTime.textContent = '0:00';
        var limit = state.site.maxVoiceSec || 300;
        rec.timer = setInterval(function () {
          if (!rec) return;
          var s = Math.floor((Date.now() - rec.startedAt) / 1000);
          if (recTime) recTime.textContent = fmtSec(s);
          if (s >= limit) { try { rec.recorder.stop(); } catch (e) { } }
        }, 500);
      }).catch(function (e) {
        var name = (e && e.name) || '';
        if (name === 'NotAllowedError' || name === 'SecurityError') UI.toast(T('messages.micDenied'), 'err');
        else if (name === 'NotFoundError' || name === 'DevicesNotFoundError') UI.toast(T('messages.micMissing'), 'err');
        else if (name === 'NotReadableError') UI.toast(T('messages.micBusy'), 'err');
        else UI.toast(T('messages.micFailed'), 'err');
      });
    });

    if (recStop) recStop.addEventListener('click', function () {
      if (!rec) return;
      try { rec.recorder.stop(); } catch (e) { recReset(); }
    });
    if (recCancel) recCancel.addEventListener('click', function () {
      if (!rec) return;
      rec.cancelled = true;
      try { rec.recorder.stop(); } catch (e) { recReset(); }
    });
    var voiceX = document.getElementById('chat-voice-x');
    if (voiceX) voiceX.addEventListener('click', clearVoice);

    function submit() {
      var text = ta.value.trim();
      var voice = state.im.voice;
      var doc = state.im.file;
      var album = state.im.album || [];
      var clip = state.im.clip || '';
      if (!text && !album.length && !voice && !doc && !clip) { ta.focus(); return; }
      sendBtn.disabled = true;
      var payload = {
        to: withId,
        body: text,
        image: '',
        audio: voice ? voice.data : '',
        audioSec: voice ? voice.sec : 0,
        video: state.im.clip || '',
        file: doc ? doc.data : '',
        fileName: doc ? doc.name : '',
        replyTo: state.im.replyTo || 0
      };
      if (album.length > 1) payload.images = album;
      else if (album.length === 1) payload.image = album[0];
      Api.request('POST', '/api/messages/send', payload, function (err, data) {
        sendBtn.disabled = false;
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        ta.value = '';
        autoGrow(ta);
        // the draft became a message, so there is nothing left to keep
        setDraft(withId, '');
        state.im.image = '';
        state.im.album = [];
        state.im.clip = '';
        file.value = '';
        clearAttachment();
        clearVoice();
        clearDoc();
        clearReply();
        // a sent message makes the "when" panel stale, so it closes with it
        toggleWhen(false);
        appendMessages([data.message], other, true);
        SoundFX.play('message');
        refreshThreads();
      });
    }

    // ------------------------------------------------------------- stickers
    // A sticker is sent on click, not staged: that is the whole point of them.
    // They live on the second page of the same picker as the emoji.
    function sendSticker(id) {
      if (!id) return;
      Api.request('POST', '/api/messages/send',
        { to: withId, body: '', sticker: id, replyTo: state.im.replyTo || 0 }, function (err, data) {
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          clearReply();
          appendMessages([data.message], other, true);
          SoundFX.play('message');
          refreshThreads();
        });
    }

    function renderStickers(data) {
      if (!stickerPage) return;
      var packs = (data && data.packs) || [];
      var canCreate = !!(data && data.canCreate);
      stickerMeta = data || {};
      var html = '';
      var tabs = '';
      for (var p = 0; p < packs.length; p++) {
        var pk = packs[p];
        tabs += '<button type="button" class="sticker-tab' + (p === 0 ? ' active' : '') +
          '" data-pack="' + UI.attr(pk.id) + '"' + (pk.mine ? ' title="' + UI.attr(T('stickers.mine')) + '"' : '') +
          '>' + (pk.mine ? UI.icon('user') + ' ' : '') + UI.esc(pk.name) + '</button>';
        html += '<div class="sticker-page' + (p === 0 ? '' : ' hidden') + '" data-pack="' + UI.attr(pk.id) + '">';
        if (pk.mine) html += '<div class="sticker-bar" data-pack="' + UI.attr(pk.id) + '">' +
          '<button type="button" class="sticker-tool sticker-add" data-pack="' + UI.attr(pk.id) + '">' +
          UI.icon('plus') + ' ' + T('stickers.add') + '</button>' +
          '<button type="button" class="sticker-tool sticker-rename" data-pack="' + UI.attr(pk.id) + '" data-name="' +
          UI.attr(pk.name) + '">' + UI.icon('pen') + '</button>' +
          '<button type="button" class="sticker-tool sticker-share' + (pk.shared ? ' on' : '') + '" data-pack="' +
          UI.attr(pk.id) + '" data-shared="' + (pk.shared ? '1' : '0') + '" title="' +
          UI.attr(pk.shared ? T('stickers.shared') : T('stickers.private')) + '">' +
          UI.icon(pk.shared ? 'share-nodes' : 'lock') + '</button>' +
          '<button type="button" class="sticker-tool sticker-del" data-pack="' + UI.attr(pk.id) + '" data-name="' +
          UI.attr(pk.name) + '" title="' + UI.attr(T('stickers.deletePack')) + '">' + UI.icon('trash') + '</button>' +
          '</div>';
        // somebody else's shared pack: the only thing you can do to it is complain
        else if (pk.shared) html += '<div class="sticker-bar"><span class="sticker-tool sticker-owner">' +
          UI.icon('user') + ' ' + UI.esc(T('stickers.byOwner')) + '</span>' +
          '<button type="button" class="sticker-tool sticker-report" data-pack="' + UI.attr(pk.id) + '" data-name="' +
          UI.attr(pk.name) + '">' + UI.icon('flag') + ' ' + T('stickers.report') + '</button></div>';
        for (var s = 0; s < pk.stickers.length; s++) {
          var st = pk.stickers[s];
          html += '<button type="button" class="sticker-item" data-sticker="' + UI.attr(st.id) + '" title="' +
            UI.attr(st.id) + '"><img src="' + UI.attr(UI.safeUrl(st.url)) + '" alt="" loading="lazy">' +
            (pk.mine ? '<span class="sticker-x" data-sticker="' + UI.attr(st.id) + '" title="' +
              UI.attr(T('common.delete')) + '">' + UI.icon('xmark') + '</span>' : '') +
            '</button>';
        }
        if (!pk.stickers.length) {
          html += '<div class="tiny muted" style="grid-column:1/-1;padding:8px">' + T('stickers.empty') + '</div>';
        }
        html += '</div>';
      }
      if (canCreate) {
        tabs += '<button type="button" class="sticker-tab sticker-new" title="' + UI.attr(T('stickers.newPack')) + '">' +
          UI.icon('plus') + '</button>';
      }
      stickerPage.innerHTML = '<div class="sticker-tabs">' + tabs + '</div>' + html +
        (!canCreate && data && data.customEnabled && data.vipOnly
          ? '<div class="sticker-vip-hint">' + UI.icon('crown') + ' ' + T('stickers.vipHint') + '</div>'
          : '') +
        '<input type="file" id="sticker-file" accept="image/png,image/jpeg,image/gif,image/webp" class="hidden">';

      var tabBtns = stickerPage.querySelectorAll('.sticker-tab');
      for (var t = 0; t < tabBtns.length; t++) {
        tabBtns[t].addEventListener('click', function () {
          if (this.className.indexOf('sticker-new') >= 0) { newStickerPack(); return; }
          var pack = this.getAttribute('data-pack');
          var all = stickerPage.querySelectorAll('.sticker-tab');
          for (var a = 0; a < all.length; a++)
            all[a].className = 'sticker-tab' + (all[a].getAttribute('data-pack') === pack ? ' active' : '') +
              (all[a].className.indexOf('sticker-new') >= 0 ? ' sticker-new' : '');
          var pages = stickerPage.querySelectorAll('.sticker-page');
          for (var b = 0; b < pages.length; b++)
            pages[b].className = 'sticker-page' + (pages[b].getAttribute('data-pack') === pack ? '' : ' hidden');
        });
      }
      var items = stickerPage.querySelectorAll('.sticker-item');
      for (var i = 0; i < items.length; i++) {
        items[i].addEventListener('click', function (e) {
          var x = e.target && e.target.closest ? e.target.closest('.sticker-x') : null;
          if (x) { e.stopPropagation(); removeSticker(x.getAttribute('data-sticker')); return; }
          sendSticker(this.getAttribute('data-sticker'));
          emojiPop.className = 'emoji-pop hidden';
        });
      }
      bindStickerTools();
    }

    /// <summary>
    /// The manage row above an own pack: add a picture, rename, share, delete.
    /// Kept in one place because every one of them has to reload the catalogue
    /// afterwards, and the picker is rebuilt from the server's answer - never
    /// patched locally, so what you see is what the server actually stored.
    /// </summary>
    function bindStickerTools() {
      var adds = stickerPage.querySelectorAll('.sticker-add');
      for (var a = 0; a < adds.length; a++) {
        adds[a].addEventListener('click', function () {
          var pack = this.getAttribute('data-pack');
          var input = document.getElementById('sticker-file');
          if (!input) return;
          input.setAttribute('data-pack', pack);
          input.click();
        });
      }
      var file = document.getElementById('sticker-file');
      if (file) file.addEventListener('change', function () {
        var f = this.files && this.files[0];
        var pack = this.getAttribute('data-pack');
        this.value = '';
        if (!f) return;
        var kb = (stickerMeta && stickerMeta.maxKb) || 512;
        UI.fileToDataUrl(f, kb * 1024, function (err, dataUrl) {
          if (err) {
            UI.toast(err === 'too-large' ? T('stickers.tooBig', kb) : T('stickers.badImage'), 'err');
            return;
          }
          Api.request('POST', '/api/stickers/add', { pack: pack, image: dataUrl }, function (e2, d2) {
            if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
            UI.toast(T('stickers.added'), 'ok');
            SoundFX.play('success');
            loadStickers(true);
          });
        });
      });

      var renames = stickerPage.querySelectorAll('.sticker-rename');
      for (var r = 0; r < renames.length; r++) {
        renames[r].addEventListener('click', function () {
          var pack = this.getAttribute('data-pack');
          var name = this.getAttribute('data-name');
          UI.prompt({ title: T('stickers.renamePack'), label: T('stickers.packName'), value: name,
            maxlength: 40, icon: 'pen' }, function (v) {
            if (v === null) return;
            Api.request('POST', '/api/stickers/pack/update', { id: pack, name: v }, function (e2) {
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              loadStickers(true);
            });
          });
        });
      }

      var shares = stickerPage.querySelectorAll('.sticker-share');
      for (var sh = 0; sh < shares.length; sh++) {
        shares[sh].addEventListener('click', function () {
          var pack = this.getAttribute('data-pack');
          var on = this.getAttribute('data-shared') !== '1';
          Api.request('POST', '/api/stickers/pack/update', { id: pack, shared: on }, function (e2) {
            if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
            UI.toast(on ? T('stickers.nowShared') : T('stickers.nowPrivate'), 'ok');
            loadStickers(true);
          });
        });
      }

      var dels = stickerPage.querySelectorAll('.sticker-del');
      for (var d = 0; d < dels.length; d++) {
        dels[d].addEventListener('click', function () {
          var pack = this.getAttribute('data-pack');
          var name = this.getAttribute('data-name');
          UI.confirm(T('stickers.deletePack'), T('stickers.deletePackHint', name), T('common.delete'), function () {
            Api.request('POST', '/api/stickers/pack/delete', { id: pack }, function (e2) {
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              UI.toast(T('stickers.packDeleted'), 'ok');
              loadStickers(true);
            });
          });
        });
      }

      // reporting somebody else's pack: the target is the numeric id, because the
      // report table stores numbers and "u12" is a display detail
      var reports = stickerPage.querySelectorAll('.sticker-report');
      for (var rp = 0; rp < reports.length; rp++) {
        reports[rp].addEventListener('click', function () {
          var raw = String(this.getAttribute('data-pack') || '');
          var id = Number(raw.replace(/^u/, ''));
          var name = this.getAttribute('data-name');
          if (!id) return;
          UI.modal({
            title: T('stickers.report'),
            icon: 'flag',
            body: '<div class="tiny muted" style="margin-bottom:8px">' + UI.esc(T('stickers.reportHint', name)) + '</div>' +
              '<div class="field" style="margin-bottom:0"><label>' + T('stickers.reportReason') + '</label>' +
              '<textarea class="input" id="sticker-report-reason" rows="3" maxlength="1000"></textarea></div>',
            actions: [
              { label: T('common.cancel'), cls: 'btn-ghost' },
              {
                label: T('stickers.report'), cls: 'btn-danger', onClick: function (box) {
                  var reason = box.querySelector('#sticker-report-reason').value.trim();
                  if (reason.length < 3) { UI.toast(T('stickers.reportShort'), 'err'); return false; }
                  Api.request('POST', '/api/report', { type: 'sticker', target: id, reason: reason }, function (e2) {
                    if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
                    UI.toast(T('stickers.reported'), 'ok');
                  });
                }
              }
            ]
          });
        });
      }
    }

    function newStickerPack() {
      UI.prompt({ title: T('stickers.newPack'), label: T('stickers.packName'),
        placeholder: T('stickers.packNameHint'), maxlength: 40, icon: 'icons' }, function (v) {
        if (v === null || !String(v).trim()) return;
        Api.request('POST', '/api/stickers/pack', { name: v }, function (err, data) {
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          UI.toast(T('stickers.packCreated'), 'ok');
          SoundFX.play('success');
          loadStickers(true);
          // open the new pack straight away: it is empty and waiting for pictures
          setTimeout(function () {
            var btn = stickerPage.querySelector('.sticker-tab[data-pack="' + data.id + '"]');
            if (btn) btn.click();
          }, 300);
        });
      });
    }

    function removeSticker(id) {
      UI.confirm(T('common.delete'), T('stickers.removeStickerHint'), T('common.delete'), function () {
        Api.request('POST', '/api/stickers/remove', { id: id }, function (err) {
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          loadStickers(true);
        });
      });
    }

    function loadStickers(force) {
      if (!stickerPage) return;
      if (stickersLoaded && !force) return;
      stickerPage.innerHTML = '<div class="center" style="padding:14px">' + UI.spinner() + '</div>';
      Api.request('GET', '/api/stickers', null, function (err, data) {
        if (err) {
          stickerPage.innerHTML = '<div class="tiny muted" style="padding:10px">' + UI.esc(Api.errorText(err)) + '</div>';
          return;
        }
        stickersLoaded = true;
        renderStickers(data || {});
      });
    }

    form.addEventListener('submit', function (e) { e.preventDefault(); submit(); });
    bindBubbles(document.getElementById('chat-body'));
    state.im.stopRec = recReset;
  }

  function insertAtCursor(ta, text) {
    if (!ta) return;
    var start = ta.selectionStart || 0;
    var end = ta.selectionEnd || 0;
    ta.value = ta.value.substring(0, start) + text + ta.value.substring(end);
    var pos = start + text.length;
    try { ta.setSelectionRange(pos, pos); } catch (e) { }
    ta.focus();
    autoGrow(ta);
  }

  function appendMessages(list, other, mineNow) {
    var body = document.getElementById('chat-body');
    if (!body || !list || !list.length) return;
    var atBottom = (body.scrollHeight - body.scrollTop - body.clientHeight) < 90;
    var existing = {};
    var nodes = body.querySelectorAll('.bubble-row');
    for (var e = 0; e < nodes.length; e++) existing[nodes[e].getAttribute('data-id')] = 1;
    var html = '';
    var lastDay = '';
    var prev = body.querySelectorAll('.chat-day');
    if (prev.length) lastDay = prev[prev.length - 1].textContent;
    for (var i = 0; i < list.length; i++) {
      if (existing[String(list[i].id)]) continue;
      var day = dayLabel(list[i].created);
      if (day && day !== lastDay) { html += '<div class="chat-day">' + UI.esc(day) + '</div>'; lastDay = day; }
      html += bubbleHtml(list[i], other);
    }
    if (!html) return;
    body.insertAdjacentHTML('beforeend', html);
    if (state.im.last < list[list.length - 1].id) state.im.last = list[list.length - 1].id;
    var chat = document.getElementById('chat');
    if (chat) chat.setAttribute('data-last', String(state.im.last));
    if (atBottom || mineNow) body.scrollTop = body.scrollHeight;
    bindBubbles(body);
  }

  function forwardMessage(messageId) {
    var body = '<div class="field"><label>' + T('messages.forwardTo') + '</label>' +
      '<input class="input" id="fwd-q" type="search" placeholder="' + UI.attr(T('people.search')) + '" autocomplete="off"></div>' +
      '<div class="fwd-list" id="fwd-list"><div class="center" style="padding:16px">' + UI.spinner() + '</div></div>';

    var close = UI.modal({
      title: T('messages.forward'),
      icon: 'share',
      body: body,
      actions: [{ label: T('common.cancel'), cls: 'btn-ghost' }]
    });

    var boxes = document.querySelectorAll('.modal');
    var box = boxes[boxes.length - 1];
    if (!box) return;
    var list = box.querySelector('#fwd-list');
    var input = box.querySelector('#fwd-q');
    var threads = [];

    function render(users) {
      if (!users.length) {
        list.innerHTML = '<div class="tiny muted" style="padding:10px">' + T('messages.noThreads') + '</div>';
        return;
      }
      var html = '';
      for (var i = 0; i < users.length; i++) {
        var u = users[i];
        html += '<button type="button" class="fwd-item" data-id="' + u.id + '">' + UI.avatar(u, 30) +
          '<span class="name">' + UI.esc(u.displayName || u.username) + '</span></button>';
      }
      list.innerHTML = html;
      var items = list.querySelectorAll('.fwd-item');
      for (var k = 0; k < items.length; k++) {
        items[k].addEventListener('click', function () {
          var to = Number(this.getAttribute('data-id'));
          items = list.querySelectorAll('.fwd-item');
          for (var z = 0; z < items.length; z++) items[z].disabled = true;
          Api.request('POST', '/api/messages/forward', { id: Number(messageId), to: to }, function (err) {
            if (err) {
              for (var y = 0; y < items.length; y++) items[y].disabled = false;
              UI.toast(Api.errorText(err), 'err');
              return;
            }
            UI.toast(T('messages.forwarded'), 'ok');
            SoundFX.play('message');
            if (close) close();
            refreshThreads();
          });
        });
      }
    }

    Api.request('GET', '/api/messages/threads', null, function (err, data) {
      if (err) { list.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      threads = ((data && data.threads) || []).map(function (t) { return t.other; });
      render(threads);
    });

    var timer = null;
    var seq = 0;
    input.addEventListener('input', function () {
      if (timer) clearTimeout(timer);
      timer = setTimeout(function () {
        var q = input.value.trim();
        if (q.length < 2) { render(threads); return; }
        var my = ++seq;
        Api.request('GET', '/api/people?q=' + encodeURIComponent(q) + '&limit=20', null, function (e2, d2) {
          if (my !== seq) return;
          if (e2) { list.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(e2)) + '</div>'; return; }
          render((d2 && d2.users) || []);
        });
      }, 280);
    });
  }

  function bindBubbles(scope) {
    var zooms = (scope || document).querySelectorAll('.msg-img, .msg-album img');
    for (var z = 0; z < zooms.length; z++) {
      if (zooms[z].getAttribute('data-bound')) continue;
      zooms[z].setAttribute('data-bound', '1');
      zooms[z].addEventListener('click', function () { UI.imageModal(this.getAttribute('src')); });
    }

    var forwards = (scope || document).querySelectorAll('.msg-forward');
    for (var f = 0; f < forwards.length; f++) {
      if (forwards[f].getAttribute('data-bound')) continue;
      forwards[f].setAttribute('data-bound', '1');
      forwards[f].addEventListener('click', function (e) {
        e.preventDefault();
        forwardMessage(this.getAttribute('data-id'));
      });
    }

    var reacts = (scope || document).querySelectorAll('.msg-react');
    for (var r = 0; r < reacts.length; r++) {
      if (reacts[r].getAttribute('data-bound')) continue;
      reacts[r].setAttribute('data-bound', '1');
      reacts[r].addEventListener('click', function (e) {
        e.preventDefault();
        openReactionPicker(this, this.getAttribute('data-id'));
      });
    }

    var chips = (scope || document).querySelectorAll('.reaction-chip');
    for (var c = 0; c < chips.length; c++) {
      if (chips[c].getAttribute('data-bound')) continue;
      chips[c].setAttribute('data-bound', '1');
      chips[c].addEventListener('click', function () {
        sendReaction(this.getAttribute('data-id'), this.getAttribute('data-emoji'));
      });
    }

    var replies = (scope || document).querySelectorAll('.msg-reply');
    for (var r = 0; r < replies.length; r++) {
      if (replies[r].getAttribute('data-bound')) continue;
      replies[r].setAttribute('data-bound', '1');
      replies[r].addEventListener('click', function (e) {
        e.preventDefault();
        var row = this;
        while (row && row.className.indexOf('bubble-row') < 0) row = row.parentNode;
        if (!row) return;
        var textEl = row.querySelector('.msg-text');
        var imgEl = row.querySelector('.msg-img');
        var preview = textEl ? textEl.textContent : (imgEl ? T('messages.photo') : '');
        state.im.replyTo = Number(row.getAttribute('data-id'));
        var bar = document.getElementById('chat-reply');
        var name = document.getElementById('chat-reply-name');
        var txt = document.getElementById('chat-reply-text');
        var mine = row.className.indexOf('mine') >= 0;
        var o = state.im.other || {};
        if (name) name.textContent = mine ? T('common.you') : (o.displayName || o.username || '');
        if (txt) txt.textContent = String(preview).substring(0, 80);
        if (bar) bar.className = 'chat-reply';
        var ta = document.getElementById('chat-text');
        if (ta) ta.focus();
      });
    }

    var dels = (scope || document).querySelectorAll('.msg-del');
    for (var i = 0; i < dels.length; i++) {
      if (dels[i].getAttribute('data-bound')) continue;
      dels[i].setAttribute('data-bound', '1');
      dels[i].addEventListener('click', function (e) {
        e.preventDefault();
        var id = this.getAttribute('data-id');
        var row = this;
        while (row && row.className.indexOf('bubble-row') < 0) row = row.parentNode;
        UI.confirm(T('common.delete'), T('messages.deleteConfirm'), T('common.delete'), function () {
          Api.request('POST', '/api/messages/delete', { id: Number(id) }, function (err) {
            if (err) { UI.toast(Api.errorText(err), 'err'); return; }
            if (row && row.parentNode) row.parentNode.removeChild(row);
            refreshThreads();
          });
        }, true);
      });
    }
    // "delete for everyone" and the pin toggle
    var revokes = (scope || document).querySelectorAll('.msg-revoke');
    for (var rv = 0; rv < revokes.length; rv++) {
      if (revokes[rv].getAttribute('data-bound')) continue;
      revokes[rv].setAttribute('data-bound', '1');
      revokes[rv].addEventListener('click', function (e) {
        e.preventDefault();
        var id = Number(this.getAttribute('data-id'));
        UI.confirm(T('messages.revoke'), T('messages.revokeConfirm'), T('messages.revoke'), function () {
          Api.request('POST', '/api/messages/revoke', { id: id }, function (err) {
            if (err) { UI.toast(Api.errorText(err), 'err'); return; }
            UI.toast(T('messages.revoked'), 'ok');
            loadConversation(state.im.withId, true);
          });
        }, true);
      });
    }

    var pins = (scope || document).querySelectorAll('.msg-pin-btn');
    for (var pn = 0; pn < pins.length; pn++) {
      if (pins[pn].getAttribute('data-bound')) continue;
      pins[pn].setAttribute('data-bound', '1');
      pins[pn].addEventListener('click', function (e) {
        e.preventDefault();
        var id = Number(this.getAttribute('data-id'));
        var on = this.getAttribute('data-on') !== '1';
        var btn = this;
        btn.disabled = true;
        Api.request('POST', '/api/messages/pin', { id: id, on: on }, function (err) {
          btn.disabled = false;
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          UI.toast(T(on ? 'messages.pinnedToast' : 'messages.unpinnedToast'), 'ok');
          loadConversation(state.im.withId, true);
        });
      });
    }

    // clicking a quote scrolls to the quoted message
    var quotes = (scope || document).querySelectorAll('.msg-quote');
    for (var q = 0; q < quotes.length; q++) {
      if (quotes[q].getAttribute('data-bound')) continue;
      quotes[q].setAttribute('data-bound', '1');
      quotes[q].addEventListener('click', function () {
        var row = this;
        while (row && row.className.indexOf('bubble-row') < 0) row = row.parentNode;
        var id = row ? row.getAttribute('data-id') : '';
        var text = this.querySelector('span');
        if (!text) return;
        var target = null;
        var rows = document.querySelectorAll('.bubble-row');
        for (var i = 0; i < rows.length; i++) {
          if (rows[i] !== row && rows[i].querySelector('.msg-text, .msg-img') &&
              rows[i].innerText.indexOf(text.textContent) >= 0) { target = rows[i]; break; }
        }
        if (target && target.scrollIntoView) { try { target.scrollIntoView({ block: 'center', behavior: 'smooth' }); } catch (e) { } }
      });
    }
  }

  function setPresence(typing) {
    var el = document.getElementById('chat-presence');
    if (!el) return;
    el.innerHTML = typing ? '<span class="typing-dots"><i></i><i></i><i></i></span> ' + T('messages.typing') : '';
    if (!typing) {
      var o = state.im.other || {};
      el.textContent = o.online ? T('profile.online') : '@' + (o.username || '');
    }
  }

  function setReadUpTo(iso) {
    var el = document.getElementById('chat-read');
    if (!el) return;
    if (!iso) { el.className = 'tiny muted chat-read hidden'; el.textContent = ''; return; }
    el.className = 'tiny muted chat-read';
    el.textContent = T('messages.readUpTo', UI.formatTime(iso));
  }

  function markTicks(read) {
    if (!read) return;
    var ticks = document.querySelectorAll('.bubble-row.mine .tick');
    for (var i = 0; i < ticks.length; i++) ticks[i].className = 'tick read';
  }

  /// Long poll the open conversation: new messages, typing and read receipts.
  function startMessageLoop(withId) {
    if (!(state.site && state.site.liveNotifications)) return;
    // one loop per conversation, and any older loop dies on its next callback
    state.im.loopToken = (state.im.loopToken || 0) + 1;
    var token = state.im.loopToken;

    function alive() {
      return App.state.route === 'im' && state.im.withId === withId &&
        state.im.loopToken === token;
    }

    function pump() {
      if (!alive()) return;
      if (document.hidden) { setTimeout(pump, 2500); return; }
      var after = state.im.last || 0;
      Api.request('GET', '/api/messages/wait?with=' + withId + '&after=' + after, null, function (err, data) {
        if (!alive()) return;
        if (err) { setTimeout(pump, 4000); return; }
        if (data && data.busy) { setTimeout(pump, 3000); return; }
        if (data.messages && data.messages.length) {
          appendMessages(data.messages, state.im.other || {}, false);
          SoundFX.play('message');
          refreshThreads();
        }
        // a revoke or a pin touched a message we already had: reload the thread
        if (typeof data.rev === 'number' && data.rev !== Number(state.im.rev || 0)) {
          state.im.rev = data.rev;
          loadConversation(withId, true);
        }
        setPresence(!!data.typing);
        markTicks(!!data.read);
        setReadUpTo(data.readUpTo || '');
        if (typeof data.unread === 'number') App.setBadge('badge-msg', data.unread);
        pump();
      });
    }
    pump();
  }

  function refreshThreads() {
    // while the search box has a query, the list shows results; don't overwrite it
    var qBox = document.getElementById('thread-q');
    if (qBox && qBox.value.trim().length >= 2) return;
    Api.request('GET', '/api/messages/threads', null, function (err, data) {
      if (err) return;
      var box = document.getElementById('thread-list');
      if (!box) return;
      var threads = data.threads || [];
      var h = '';
      for (var i = 0; i < threads.length; i++) h += threadHtml(threads[i], state.im.withId);
      box.innerHTML = h || '<div class="empty" style="padding:24px 10px">' + UI.icon('inbox') + '<b>' + T('messages.noThreads') + '</b></div>';
      bindThreads(box);
      if (typeof data.unread === 'number') App.setBadge('badge-msg', data.unread);
    });
  }

  function bindThreadSearch() {
    var form = document.getElementById('thread-search');
    var input = document.getElementById('thread-q');
    if (!form || !input) return;
    var timer = null;
    var seq = 0;

    function schedule() {
      if (timer) clearTimeout(timer);
      timer = setTimeout(function () {
        var q = input.value.trim();
        if (q.length < 2) { refreshThreads(); return; }
        var my = ++seq;
        Api.request('GET', '/api/messages/search?q=' + encodeURIComponent(q) + '&limit=40', null, function (err, data) {
          if (my !== seq) return;
          var box = document.getElementById('thread-list');
          if (!box) return;
          if (err) {
            box.innerHTML = '<div class="alert err" style="margin:8px">' + UI.esc(Api.errorText(err)) + '</div>';
            return;
          }
          box.innerHTML = searchResultsHtml((data && data.results) || [], q);
        });
      }, 300);
    }

    input.addEventListener('input', schedule);
    input.addEventListener('search', schedule);
    form.addEventListener('submit', function (e) { e.preventDefault(); schedule(); });
  }

  function markMatch(text, q) {
    var raw = String(text || '');
    var safe = UI.esc(raw);
    if (!q) return safe;
    var needle = UI.esc(q);
    var idx = safe.toLowerCase().indexOf(needle.toLowerCase());
    if (idx < 0) return safe;
    return safe.substring(0, idx) + '<mark>' + safe.substring(idx, idx + needle.length) + '</mark>' +
      safe.substring(idx + needle.length);
  }

  function searchResultsHtml(results, q) {
    if (!results.length) {
      return UI.empty('magnifying-glass', T('messages.searchEmpty'), T('messages.searchEmptyHint'));
    }
    var html = '<div class="search-count tiny muted">' + T('messages.searchFound', results.length) + '</div>';
    for (var i = 0; i < results.length; i++) {
      var r = results[i];
      var m = r.message || {};
      var p = r.peer || {};
      html += '<a class="thread search-hit" href="#/im/' + p.id + '">' + UI.avatar(p, 34) +
        '<div class="thread-main"><div class="name">' + UI.esc(p.displayName || p.username) + '</div>' +
        '<div class="last">' + (m.mine ? UI.icon('reply') + ' ' : '') + markMatch(m.body, q) + '</div></div>' +
        '<div class="thread-side"><span class="thread-time">' + UI.timeAgo(m.created) + '</span></div></a>';
    }
    return html;
  }

  // ---------------------------------------------------------------- groups

  views.groups = function (main, r) {
    main.innerHTML = spinnerCard();
    Api.request('GET', '/api/groups', null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var groups = data.groups || [];
      var html = '<div class="card"><div class="card-h">' + UI.icon('people-group') + ' ' + T('groups.title') +
        '<span class="right"><button class="btn btn-xs btn-primary" id="group-new">' + UI.icon('plus') + ' ' + T('groups.create') + '</button></span></div><div class="card-b">';
      if (!groups.length) html += UI.empty('people-group', T('groups.empty'));
      else {
        html += '<div class="user-grid">';
        for (var i = 0; i < groups.length; i++) {
          var g = groups[i];
          html += '<div class="user-card"><a href="#/group/' + g.id + '">' + UI.avatar({ id: g.id, displayName: g.name, avatar: g.avatar }, 52) + '</a>' +
            '<a class="name" href="#/group/' + g.id + '">' + UI.esc(g.name) + '</a>' +
            '<div class="sub">' + T('groups.members') + ': ' + g.members + ' · ' + (g.visibility === 'private' ? T('groups.private') : T('groups.public')) + '</div></div>';
        }
        html += '</div>';
      }
      html += '</div></div>';
      main.innerHTML = html;
      var nb = document.getElementById('group-new');
      if (nb) nb.addEventListener('click', newGroupModal);
    });
  };

  function newGroupModal() {
    UI.modal({
      title: T('groups.create'),
      icon: 'people-group',
      body: '<div class="field"><label>' + T('groups.name') + '</label><input class="input" id="g-name" maxlength="80"></div>' +
        '<div class="field"><label>' + T('groups.description') + '</label><textarea class="textarea" id="g-desc" maxlength="2000"></textarea></div>' +
        '<div class="field"><label>' + T('groups.visibility') + '</label><select class="select" id="g-vis"><option value="public">' + T('groups.public') + '</option><option value="private">' + T('groups.private') + '</option></select></div>',
      actions: [
        { label: T('common.cancel'), cls: 'btn-ghost' },
        {
          label: T('common.create'), cls: 'btn-primary', onClick: function (box) {
            var name = box.querySelector('#g-name').value.trim();
            if (name.length < 2) { UI.toast(T('groups.name'), 'err'); return false; }
            Api.request('POST', '/api/group/create', {
              name: name,
              description: box.querySelector('#g-desc').value,
              visibility: box.querySelector('#g-vis').value
            }, function (err, data) {
              if (err) { UI.toast(Api.errorText(err), 'err'); return; }
              SoundFX.play('success');
              App.go('#/group/' + data.group.id);
            });
          }
        }
      ]
    });
  }

  views.group = function (main, r) {
    var id = r.parts[1];
    main.innerHTML = spinnerCard();
    Api.request('GET', '/api/group?id=' + encodeURIComponent(id), null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var g = data.group;
      var roleLabel = g.role === 'owner' ? T('groups.roleOwner')
        : g.role === 'editor' ? T('groups.roleEditor')
        : g.role === 'member' ? T('groups.roleMember') : '';
      var html = '<div class="card"><div class="group-head">' +
        UI.avatar({ id: g.id, displayName: g.name, avatar: g.avatar }, 72, false) +
        '<div style="flex:1;min-width:0"><h1>' + UI.esc(g.name) + ' ' +
        (roleLabel ? '<span class="badge role-' + g.role + '">' + UI.esc(roleLabel) + '</span>' : '') + '</h1>' +
        '<div class="desc">' + UI.esc(g.description || '') + '</div>' +
        '<div class="tiny" style="opacity:.8;margin-top:4px">' + T('groups.members') + ': ' + g.members +
        ' · ' + (g.visibility === 'private' ? T('groups.private') : T('groups.public')) +
        (g.editors ? ' · ' + T('groups.editors') + ': ' + g.editors : '') + '</div></div>' +
        (g.canManage ? '<button class="btn" id="group-edit">' + UI.icon('pen') + ' ' + T('groups.edit') + '</button>' : '') +
        (data.limited && !g.isMember ? '' :
        '<button class="btn" id="group-toggle">' + (g.isMember ? (g.isOwner ? UI.icon('crown') + ' ' + T('groups.owner') : UI.icon('right-from-bracket') + ' ' + T('groups.leave'))
          : (g.requested ? UI.icon('clock') + ' ' + T('groups.requested') : UI.icon('plus') + ' ' + T('groups.join'))) + '</button>') +
        '</div><div class="card-b">';

      // tabs: wall, the moderation queue and join requests (moderators only)
      var tab = App.qs('tab') || 'posts';
      if (!g.canModerate && (tab === 'queue' || tab === 'requests')) tab = 'posts';
      html += '<div class="feed-tabs">' +
        '<a class="tab2' + (tab === 'posts' ? ' active' : '') + '" href="#/group/' + g.id + '">' + T('groups.posts') + '</a>' +
        (g.canModerate ? '<a class="tab2' + (tab === 'queue' ? ' active' : '') + '" href="#/group/' + g.id + '?tab=queue">' +
          T('groups.queue') + (g.pending ? ' <span class="count">' + g.pending + '</span>' : '') + '</a>' : '') +
        (g.canModerate ? '<a class="tab2' + (tab === 'requests' ? ' active' : '') + '" href="#/group/' + g.id + '?tab=requests">' +
          T('groups.requests') + (g.requests ? ' <span class="count">' + g.requests + '</span>' : '') + '</a>' : '') +
        '</div>';

      if (tab === 'posts') {
        if (data.limited) {
          html += '<div class="card-b"><div class="alert info">' + T('groups.closedHint') + '</div>' +
            (g.requested
              ? '<div class="tiny muted">' + T('groups.requestPending') + '</div>'
              : '<button class="btn btn-primary" id="group-ask">' + UI.icon('user-clock') + ' ' +
                T('groups.askJoin') + '</button>') + '</div>';
        } else {
          if (g.canPost) html += App.composerHtml(0);
          else if (g.isMember) html += '<div class="alert info">' + T('groups.editorsOnly') + '</div>';
          html += '<div id="group-posts"></div><div id="group-more"></div>';
        }
      } else {
        html += '<div id="group-panel"><div class="center" style="padding:16px">' + UI.spinner() + '</div></div>';
      }
      html += '</div></div>';

      // members: moderators get role buttons, the owner gets a "remove" on everyone else
      var members = data.members || [];
      var ownerId = (g.owner && g.owner.id) || 0;
      var editorIds = {};
      var editors = data.editors || [];
      for (var e = 0; e < editors.length; e++) editorIds[editors[e].id] = true;
      html += '<div class="card"><div class="card-h">' + UI.icon('users') + ' ' + T('groups.members') +
        '<span class="right tiny muted">' + g.members + '</span></div><div class="card-b"><div class="user-grid">';
      for (var i = 0; i < members.length; i++) {
        var m = members[i];
        var isOwner = Number(m.id) === Number(ownerId);
        var isEditor = !!editorIds[m.id];
        var tag = isOwner ? '<span class="badge role-owner">' + T('groups.roleOwner') + '</span>'
          : isEditor ? '<span class="badge role-editor">' + T('groups.roleEditor') + '</span>' : '';
        if (g.canModerate && !isOwner) {
          var canDemote = isOwner || !isEditor || g.isOwner || (state.user && state.user.role === 'admin');
          html += '<div class="user-card"><a href="#/u/' + encodeURIComponent(m.username) + '">' + UI.avatar(m, 52) + '</a>' +
            '<a class="name" href="#/u/' + encodeURIComponent(m.username) + '">' + UI.esc(m.displayName) + ' ' + tag + '</a>' +
            '<div class="sub">' + (m.online ? T('profile.online') : '@' + UI.esc(m.username)) + '</div>' +
            '<div class="member-actions">' +
            (isEditor
              ? (canDemote ? '<button class="btn btn-xs g-role" data-id="' + m.id + '" data-role="member">' +
                  UI.icon('user-minus') + ' ' + T('groups.demote') + '</button>' : '')
              : '<button class="btn btn-xs g-role" data-id="' + m.id + '" data-role="editor">' +
                UI.icon('user-shield') + ' ' + T('groups.promote') + '</button>') +
            (g.isOwner || (state.user && state.user.role === 'admin') || !isEditor
              ? '<button class="btn btn-xs btn-danger g-kick" data-id="' + m.id + '">' + T('groups.kick') + '</button>' : '') +
            '</div></div>';
        } else {
          html += '<div class="user-card"><a href="#/u/' + encodeURIComponent(m.username) + '">' + UI.avatar(m, 52) + '</a>' +
            '<a class="name" href="#/u/' + encodeURIComponent(m.username) + '">' + UI.esc(m.displayName) + ' ' + tag + '</a>' +
            '<div class="sub">' + (m.online ? T('profile.online') : '@' + UI.esc(m.username)) + '</div></div>';
        }
      }
      html += '</div></div></div>';
      main.innerHTML = html;
      if (g.isMember && g.canPost) {
        // group posts go through /api/post with the group id
        App.bindComposer(0, g.id);
      }
      var ge = document.getElementById('group-edit');
      if (ge) ge.addEventListener('click', function () { groupEditModal(g); });

      var roles = main.querySelectorAll('.g-role');
      for (var rl = 0; rl < roles.length; rl++) {
        roles[rl].addEventListener('click', function () {
          var uid = Number(this.getAttribute('data-id'));
          var role = this.getAttribute('data-role');
          Api.request('POST', '/api/group/role', { id: g.id, user: uid, role: role }, function (e2) {
            if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
            UI.toast(role === 'editor' ? T('groups.promoted') : T('groups.demoted'), 'ok');
            SoundFX.play('success');
            App.route();
          });
        });
      }

      var kicks = main.querySelectorAll('.g-kick');
      for (var k = 0; k < kicks.length; k++) {
        kicks[k].addEventListener('click', function () {
          var uid = this.getAttribute('data-id');
          UI.confirm(T('groups.kick'), T('groups.kickConfirm'), T('groups.kick'), function () {
            Api.request('POST', '/api/group/kick', { id: g.id, user: Number(uid) }, function (e2) {
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              UI.toast(T('groups.kicked'), 'ok');
              SoundFX.play('success');
              App.route();
            });
          }, true);
        });
      }
      var tg = document.getElementById('group-toggle');
      if (tg) tg.addEventListener('click', function () {
        if (!g.isMember && g.requested) {
          // withdrawing a pending request
          Api.request('POST', '/api/group/request', { id: g.id, cancel: true }, function (err2) {
            if (err2) { UI.toast(Api.errorText(err2), 'err'); return; }
            UI.toast(T('groups.requestCancelled'), 'ok');
            App.route();
          });
          return;
        }
        var action = g.isMember ? 'leave' : 'join';
        Api.request('POST', '/api/group/' + action, { id: g.id }, function (err2, data2) {
          if (err2) { UI.toast(Api.errorText(err2), 'err'); return; }
          if (data2 && data2.requested) UI.toast(T('groups.requestSent'), 'ok');
          else UI.toast(action === 'join' ? T('groups.joined') : T('groups.left'), 'ok');
          SoundFX.play('success');
          App.route();
        });
      });

      if (tab === 'posts') {
        if (!data.limited) renderGroupPosts(g, data.posts || []);
      }
      else if (tab === 'queue') renderGroupQueue(g);
      else renderGroupRequests(g);

      var ask = document.getElementById('group-ask');
      if (ask) ask.addEventListener('click', function () {
        ask.disabled = true;
        Api.request('POST', '/api/group/request', { id: g.id }, function (e2) {
          if (e2) { ask.disabled = false; UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('groups.requestSent'), 'ok');
          SoundFX.play('success');
          App.route();
        });
      });

      App.bindFriendActions(main);
    });
  };

  // ------------------------------------------------- moderation queue

  function renderGroupQueue(g) {
    var box = document.getElementById('group-panel');
    if (!box) return;
    Api.request('GET', '/api/group/pending?id=' + g.id, null, function (err, data) {
      if (!box.parentNode) return;
      if (err) { box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var posts = (data && data.posts) || [];
      if (!posts.length) {
        box.innerHTML = UI.empty('check', T('groups.queueEmpty'), T('groups.queueEmptyHint'));
        return;
      }
      var html = '';
      for (var i = 0; i < posts.length; i++) {
        var p = posts[i];
        var author = p.author || {};
        html += '<div class="queue-item" data-post="' + p.id + '">' +
          '<div class="queue-head">' + UI.avatar(author, 32) +
          '<a href="#/profile/' + author.id + '">' + UI.esc(author.displayName || author.username || '?') + '</a>' +
          '<span class="tiny muted">' + UI.timeAgo(p.created) + '</span></div>' +
          '<div class="queue-body">' + (p.body ? UI.nl2br(UI.esc(p.body)) : '<span class="muted">—</span>') + '</div>' +
          (p.image ? '<img class="queue-image" src="' + UI.attr(UI.safeUrl(p.image)) + '" alt="">' : '') +
          '<div class="queue-actions">' +
          '<button class="btn btn-sm btn-ok q-review" data-post="' + p.id + '" data-approve="1">' +
          UI.icon('check') + ' ' + T('groups.approve') + '</button>' +
          '<button class="btn btn-sm btn-danger q-review" data-post="' + p.id + '" data-approve="0">' +
          UI.icon('xmark') + ' ' + T('groups.reject') + '</button>' +
          '</div></div>';
      }
      box.innerHTML = html;
      var buttons = box.querySelectorAll('.q-review');
      for (var b = 0; b < buttons.length; b++) {
        buttons[b].addEventListener('click', function () {
          var btn = this;
          var postId = Number(btn.getAttribute('data-post'));
          var approve = btn.getAttribute('data-approve') === '1';
          btn.disabled = true;
          Api.request('POST', '/api/group/review', {
            id: g.id, post: postId, approve: approve
          }, function (e2) {
            if (e2) { btn.disabled = false; UI.toast(Api.errorText(e2), 'err'); return; }
            UI.toast(approve ? T('groups.approved') : T('groups.rejected'), 'ok');
            SoundFX.play(approve ? 'success' : 'error');
            App.route();
          });
        });
      }
    });
  }

  function renderGroupRequests(g) {
    var box = document.getElementById('group-panel');
    if (!box) return;
    Api.request('GET', '/api/group/requests?id=' + g.id, null, function (err, data) {
      if (!box.parentNode) return;
      if (err) { box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var list = (data && data.requests) || [];
      if (!list.length) {
        box.innerHTML = UI.empty('user-clock', T('groups.noRequests'), T('groups.noRequestsHint'));
        return;
      }
      var html = '<div class="user-grid">';
      for (var i = 0; i < list.length; i++) {
        var u = list[i].account || {};
        html += '<div class="user-card"><a href="#/u/' + encodeURIComponent(u.username) + '">' + UI.avatar(u, 52) + '</a>' +
          '<a class="name" href="#/u/' + encodeURIComponent(u.username) + '">' + UI.esc(u.displayName) + '</a>' +
          '<div class="sub">@' + UI.esc(u.username) + '</div>' +
          '<div class="member-actions">' +
          '<button class="btn btn-xs btn-ok g-answer" data-id="' + u.id + '" data-accept="1">' +
          UI.icon('check') + ' ' + T('groups.accept') + '</button>' +
          '<button class="btn btn-xs btn-danger g-answer" data-id="' + u.id + '" data-accept="0">' +
          UI.icon('xmark') + '</button>' +
          '</div></div>';
      }
      html += '</div>';
      box.innerHTML = html;
      var buttons = box.querySelectorAll('.g-answer');
      for (var b = 0; b < buttons.length; b++) {
        buttons[b].addEventListener('click', function () {
          var btn = this;
          btn.disabled = true;
          Api.request('POST', '/api/group/answer', {
            id: g.id, user: Number(btn.getAttribute('data-id')),
            accept: btn.getAttribute('data-accept') === '1'
          }, function (e2) {
            if (e2) { btn.disabled = false; UI.toast(Api.errorText(e2), 'err'); return; }
            SoundFX.play('success');
            App.route();
          });
        });
      }
    });
  }

  function groupEditModal(g) {
    var avatar = UI.safeUrl(g.avatar);
    var body = '<div class="field"><label>' + T('groups.name') + '</label>' +
      '<input class="input" id="ge-name" maxlength="80" value="' + UI.attr(g.name) + '"></div>' +
      '<div class="field"><label>' + T('groups.description') + '</label>' +
      '<textarea class="textarea" id="ge-desc" rows="4" maxlength="2000">' + UI.esc(g.description || '') + '</textarea></div>' +
      '<div class="field"><label>' + T('groups.visibility') + '</label><select class="select" id="ge-vis">' +
      '<option value="public"' + (g.visibility === 'public' ? ' selected' : '') + '>' + T('groups.public') + '</option>' +
      '<option value="private"' + (g.visibility === 'private' ? ' selected' : '') + '>' + T('groups.private') + '</option>' +
      '</select><div class="hint">' + T('groups.visibilityHint') + '</div></div>' +
      '<div class="field"><label>' + T('groups.postPolicy') + '</label><select class="select" id="ge-policy">' +
      '<option value="all"' + (g.postPolicy === 'all' ? ' selected' : '') + '>' + T('groups.policyAll') + '</option>' +
      '<option value="editors"' + (g.postPolicy === 'editors' ? ' selected' : '') + '>' + T('groups.policyEditors') + '</option>' +
      '<option value="review"' + (g.postPolicy === 'review' ? ' selected' : '') + '>' + T('groups.policyReview') + '</option>' +
      '</select><div class="hint">' + T('groups.postPolicyHint') + '</div></div>' +
      '<div class="field"><label>' + T('groups.avatar') + '</label>' +
      '<div style="display:flex;gap:10px;align-items:center">' +
      UI.avatar({ id: g.id, displayName: g.name, avatar: g.avatar }, 56, false) +
      '<input type="file" id="ge-file" accept="image/png,image/jpeg,image/gif,image/webp">' +
      '</div><div class="hint">' + T('settings.avatarHint', state.site.maxAvatarKB || 512) + '</div></div>' +
      '<div style="display:flex;gap:6px;justify-content:flex-end">' +
      '<button type="button" class="btn btn-ghost" id="ge-cancel">' + T('common.cancel') + '</button>' +
      '<button type="button" class="btn btn-primary" id="ge-save">' + UI.icon('floppy-disk') + ' ' + T('common.save') + '</button>' +
      '</div>';

    UI.modal({ title: T('groups.edit'), icon: 'people-group', wide: true, body: body, actions: [] });
    var boxes = document.querySelectorAll('.modal');
    var box = boxes[boxes.length - 1];
    if (!box) return;

    function close() {
      var scrim = box.parentNode;
      if (scrim && scrim.parentNode) scrim.parentNode.removeChild(scrim);
    }

    box.querySelector('#ge-cancel').addEventListener('click', close);
    box.querySelector('#ge-save').addEventListener('click', function () {
      var btn = this;
      btn.disabled = true;
      var file = box.querySelector('#ge-file');
      var f = file && file.files && file.files[0];

      function saveMeta(done) {
        Api.request('POST', '/api/group/edit', {
          id: g.id,
          name: box.querySelector('#ge-name').value.trim(),
          description: box.querySelector('#ge-desc').value,
          visibility: box.querySelector('#ge-vis').value,
          postPolicy: box.querySelector('#ge-policy').value
        }, function (err) {
          if (err) { btn.disabled = false; UI.toast(Api.errorText(err), 'err'); return; }
          done();
        });
      }

      function saveAvatar(done) {
        if (!f) { done(); return; }
        UI.fileToDataUrl(f, (state.site.maxAvatarKB || 512) * 1024, function (e2, dataUrl) {
          if (e2) {
            btn.disabled = false;
            UI.toast(e2 === 'too-large' ? T('settings.avatarHint', state.site.maxAvatarKB) : T('errors.generic'), 'err');
            return;
          }
          Api.request('POST', '/api/group/avatar', { id: g.id, data: dataUrl }, function (e3) {
            if (e3) { btn.disabled = false; UI.toast(Api.errorText(e3), 'err'); return; }
            done();
          });
        });
      }

      saveMeta(function () {
        saveAvatar(function () {
          btn.disabled = false;
          close();
          UI.toast(T('groups.saved'), 'ok');
          SoundFX.play('success');
          App.route();
        });
      });
    });
  }

  function renderGroupPosts(g, posts) {
    var box = document.getElementById('group-posts');
    if (!box) return;
    if (!posts.length) { box.innerHTML = UI.empty('inbox', T('feed.empty'), T('feed.emptyHint')); return; }
    var h = '';
    for (var i = 0; i < posts.length; i++) h += App.postHtml(posts[i]);
    box.innerHTML = h;
    App.bindPosts(box);
    var more = document.getElementById('group-more');
    var next = posts[posts.length - 1].id;
    if (more && posts.length >= 10) {
      more.innerHTML = '<button class="load-more" id="group-load">' + T('feed.loadMore') + '</button>';
      var b = document.getElementById('group-load');
      b.addEventListener('click', function () {
        b.disabled = true;
        Api.request('GET', '/api/group/feed?id=' + g.id + '&before=' + next + '&limit=10', null, function (err, data) {
          b.disabled = false;
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          var list = data.posts || [];
          for (var j = 0; j < list.length; j++) box.insertAdjacentHTML('beforeend', App.postHtml(list[j]));
          App.bindPosts(box);
          if (!list.length || !data.hasMore) b.parentNode.removeChild(b);
          else next = data.next;
        });
      });
    }
  }

  // --------------------------------------------------------- notifications

  views.notifications = function (main, r) {
    var filter = App.qs('f') || 'all';
    if (filter !== 'unread' && filter !== 'mentions') filter = 'all';
    main.innerHTML = spinnerCard();
    Api.request('GET', '/api/notifications?limit=30', null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      state.notif = {
        filter: filter,
        all: (data && data.notifications) || [],
        next: (data && data.next) || 0,
        hasMore: !!(data && data.hasMore),
        unread: (data && data.unread) || 0,
        loading: false
      };
      renderNotifications(main);
    });
  };

  /// <summary>
  /// Renders the notification list from state.notif. Kept separate from the fetch so
  /// "load more" can append and re-render without refetching the first page - and so
  /// the grouping pass always sees the whole accumulated list, which is what lets a
  /// group merge when its second half arrives on the next page.
  /// </summary>
  function renderNotifications(main) {
    var s = state.notif;
    if (!s) return;
    var filter = s.filter;
    var list = [];
    for (var i = 0; i < s.all.length; i++) {
      var n = s.all[i];
      if (filter === 'unread' && n.read) continue;
      if (filter === 'mentions' && n.type !== 'mention') continue;
      list.push(n);
    }
    // Grouping: ten people liking one post is one row, not ten. The key is the
    // type plus the target link, so "liked your post" groups per post while
    // messages (each with its own link) stay separate.
    list = groupNotifications(list);

    function ntab(key, label, count) {
      return '<a class="tab2' + (filter === key ? ' active' : '') + '" href="#/notifications' +
        (key === 'all' ? '' : '?f=' + key) + '">' + UI.esc(label) +
        (count ? ' <span class="count" style="margin-left:4px">' + (count > 99 ? '99+' : count) + '</span>' : '') + '</a>';
    }

    var html = '<div class="card"><div class="card-h">' + UI.icon('bell') + ' ' + T('notifications.title') +
      '<span class="right"><button class="btn btn-xs" id="notif-read">' + T('notifications.markAll') + '</button></span></div>' +
      '<div class="card-b" style="padding:8px 10px 0"><div class="feed-tabs" style="margin:0">' +
      ntab('all', T('notifications.all')) +
      ntab('unread', T('notifications.unreadTab'), s.unread) +
      ntab('mentions', T('notifications.mentions')) +
      '</div></div><div class="card-b flush" id="notif-list">';
    if (!list.length) {
      html += UI.empty('bell', filter === 'unread' ? T('notifications.noUnread') : T('notifications.empty'),
        filter === 'mentions' ? T('notifications.noMentions') : '');
    } else {
      for (var j = 0; j < list.length; j++) {
        var item = list[j];
        var a = item.actor || {};
        var ic = item.type === 'like' ? 'heart' : item.type === 'comment' ? 'comment' : item.type === 'friend' ? 'user-plus'
          : item.type === 'message' ? 'envelope' : item.type === 'admin' ? 'bullhorn' : item.type === 'badge' ? 'trophy'
          : item.type === 'mention' ? 'at' : item.type === 'reaction' ? 'face-smile' : item.type === 'repost' ? 'retweet'
          : item.type === 'gift' ? 'gift' : 'bell';
        var who = a.displayName || a.username;
        var face;
        if (item.count > 1) {
          // a small stack of the faces that make up the group
          face = '<span class="notif-faces">';
          for (var f = 0; f < item.actors.length && f < 3; f++) face += UI.avatar(item.actors[f], 26);
          face += '</span>';
        } else {
          face = a.id ? UI.avatar(a, 32)
            : '<span class="gift-badge gift-badge-sm" style="--gift-color:#7c8cff">' + UI.icon('gift') + '</span>';
        }
        var label = who || T('gifts.someone');
        if (item.count > 1) label = T('notifications.grouped', who || T('gifts.someone'), item.count - 1);
        html += '<a class="notif' + (item.read ? '' : ' unread') + '" data-id="' + item.id + '"' +
          (item.ids.length > 1 ? ' data-ids="' + item.ids.join(',') + '"' : '') +
          ' href="' + UI.attr(item.link || '#/notifications') + '">' +
          face + '<div class="notif-main"><span class="who">' + UI.esc(label) + '</span> ' + UI.esc(item.text) +
          '<div class="when">' + UI.timeAgo(item.created) + '</div></div><span class="type">' + UI.icon(ic) + '</span></a>';
      }
    }
    html += '</div>';
    if (list.length && s.hasMore) {
      html += '<div class="card-f center"><button class="btn btn-sm" id="notif-more">' + T('common.loadMore') + '</button></div>';
    }
    html += '</div>';
    main.innerHTML = html;

    var b = document.getElementById('notif-read');
    if (b) b.addEventListener('click', function () {
      Api.request('POST', '/api/notifications/read', { all: true }, function (err2, d2) {
        if (err2) { UI.toast(Api.errorText(err2), 'err'); return; }
        UI.toast(T('notifications.marked'), 'ok');
        if (d2) App.setUnreadLocal(d2.unread);
        App.route();
      });
    });

    var moreBtn = document.getElementById('notif-more');
    if (moreBtn) moreBtn.addEventListener('click', function () {
      if (s.loading || !s.next) return;
      s.loading = true;
      moreBtn.disabled = true;
      Api.request('GET', '/api/notifications?limit=30&before=' + s.next, null, function (err3, d3) {
        s.loading = false;
        if (err3) { moreBtn.disabled = false; UI.toast(Api.errorText(err3), 'err'); return; }
        s.all = s.all.concat((d3 && d3.notifications) || []);
        s.next = (d3 && d3.next) || 0;
        s.hasMore = !!(d3 && d3.hasMore);
        if (d3 && typeof d3.unread === 'number') { s.unread = d3.unread; App.setUnreadLocal(d3.unread); }
        renderNotifications(main);
      });
    });

    // opening a notification marks it read - and every sibling in its group, or
    // the pill keeps counting rows the user has already dealt with
    var items = main.querySelectorAll('.notif.unread');
    for (var k = 0; k < items.length; k++) {
      items[k].addEventListener('click', function () {
        var ids = this.getAttribute('data-ids');
        var id = Number(this.getAttribute('data-id'));
        var payload;
        if (ids) {
          var parts = ids.split(','), arr = [];
          for (var z = 0; z < parts.length; z++) arr.push(Number(parts[z]));
          payload = { ids: arr };
        } else {
          payload = { id: id };
        }
        // one request per click, not one per member of the group
        Api.request('POST', '/api/notifications/read', payload, function (err4, d4) {
          if (err4 || !d4) return;
          App.setUnreadLocal(d4.unread);
        });
      });
    }
  }

  /// <summary>
  /// Collapses a notification list into groups. A group keeps the newest item's
  /// identity and text, collects the actors, and remembers every id so opening it
  /// can mark the whole group read. Order is preserved: the newest group is first.
  /// </summary>
  function groupNotifications(list) {
    var out = [];
    var byKey = {};
    for (var i = 0; i < list.length; i++) {
      var n = list[i];
      // messages and admin broadcasts are already one-per-event; grouping them
      // would hide which conversation a row belongs to
      var groupable = n.type !== 'message' && n.type !== 'admin';
      var key = groupable ? (n.type + '|' + (n.link || '')) : ('id|' + n.id);
      var g = byKey[key];
      if (!g) {
        g = {
          id: n.id, ids: [], type: n.type, text: n.text, link: n.link,
          created: n.created, read: n.read, actor: n.actor, actors: [], count: 0
        };
        if (n.actor && n.actor.id) g.actors.push(n.actor);
        byKey[key] = g;
        out.push(g);
      }
      g.ids.push(n.id);
      g.count++;
      if (!n.read) g.read = false;
      if (n.actor && n.actor.id) {
        var seen = false;
        for (var k = 0; k < g.actors.length; k++) if (g.actors[k].id === n.actor.id) seen = true;
        if (!seen) g.actors.push(n.actor);
      }
    }
    return out;
  }

  // -------------------------------------------------------------- bookmarks

  views.bookmarks = function (main) {
    var next = 0;
    main.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('bookmark') + ' ' + T('nav.bookmarks') +
      '<span class="right tiny muted" id="bm-total"></span></div>' +
      '<div class="card-b" id="bm-list"><div class="center" style="padding:22px">' + UI.spinner() + '</div></div></div>' +
      '<div id="bm-more"></div>';
    var list = document.getElementById('bm-list');
    var moreBox = document.getElementById('bm-more');
    var totalBox = document.getElementById('bm-total');

    function load(more) {
      var url = '/api/bookmarks?limit=20' + (more && next ? '&before=' + encodeURIComponent(next) : '');
      if (more) moreBox.innerHTML = '<div class="center" style="padding:10px">' + UI.spinner() + '</div>';
      Api.request('GET', url, null, function (err, data) {
        if (err) {
          list.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>';
          moreBox.innerHTML = '';
          return;
        }
        var posts = data.posts || [];
        if (totalBox) totalBox.textContent = T('bookmarks.count', data.total || 0);
        if (!more) list.innerHTML = '';
        if (!posts.length) {
          if (!more) list.innerHTML = UI.empty('bookmark', T('bookmarks.empty'), T('bookmarks.emptyHint'));
          moreBox.innerHTML = '';
          return;
        }
        var html = '';
        for (var i = 0; i < posts.length; i++) html += App.postHtml(posts[i]);
        list.insertAdjacentHTML('beforeend', html);
        App.bindPosts(list);
        next = data.next || 0;
        moreBox.innerHTML = data.hasMore
          ? '<button type="button" class="load-more" id="bm-load">' + T('feed.loadMore') + '</button>'
          : '<div class="center tiny muted" style="padding:10px">' + T('feed.noMore') + '</div>';
        var b = document.getElementById('bm-load');
        if (b) b.addEventListener('click', function () { load(true); });
      });
    }

    load(false);
  };

  // ----------------------------------------------------------------- photos

  views.photos = function (main, r) {
    var id = r.parts[1] || (state.user && state.user.id) || 0;
    var next = 0;
    var isSelf = Number(id) === Number((state.user || {}).id);
    main.innerHTML =
      '<div class="card" id="album-card"><div class="card-h">' + UI.icon('folder-open') + ' ' + T('albums.title') +
      '<span class="right">' + (isSelf ? '<button class="btn btn-xs btn-primary" id="album-new">' +
        UI.icon('plus') + ' ' + T('albums.new') + '</button>' : '') + '</span></div>' +
      '<div class="card-b" id="album-list"><div class="center" style="padding:14px">' + UI.spinner() + '</div></div></div>' +
      '<div class="card"><div class="card-h">' + UI.icon('images') + ' <span id="ph-title">' + T('photos.title') + '</span>' +
      '<span class="right tiny muted" id="ph-total"></span></div>' +
      '<div class="card-b"><div class="photo-grid wide" id="ph-grid"><div class="center" style="padding:22px;grid-column:1/-1">' + UI.spinner() + '</div></div></div></div>' +
      '<div id="ph-more"></div>';
    var grid = document.getElementById('ph-grid');
    var moreBox = document.getElementById('ph-more');

    function bindCells() {
      var cells = grid.querySelectorAll('.photo-cell');
      for (var i = 0; i < cells.length; i++) {
        if (cells[i].getAttribute('data-bound')) continue;
        cells[i].setAttribute('data-bound', '1');
        cells[i].addEventListener('click', function () {
          UI.imageModal(this.getAttribute('data-full'));
        });
      }
    }

    function load(more) {
      var url = '/api/photos?user=' + encodeURIComponent(id) + '&limit=24' + (more && next ? '&before=' + encodeURIComponent(next) : '');
      if (more) moreBox.innerHTML = '<div class="center" style="padding:10px">' + UI.spinner() + '</div>';
      Api.request('GET', url, null, function (err, data) {
        if (err) {
          grid.innerHTML = '<div class="alert err" style="grid-column:1/-1">' + UI.esc(Api.errorText(err)) + '</div>';
          moreBox.innerHTML = '';
          return;
        }
        var photos = data.photos || [];
        if (data.user) {
          var title = document.getElementById('ph-title');
          if (title) title.textContent = T('photos.of', data.user.displayName || data.user.username);
        }
        if (!more) grid.innerHTML = '';
        if (!photos.length) {
          if (!more) grid.innerHTML = '<div style="grid-column:1/-1">' + UI.empty('images', T('photos.empty'), T('photos.emptyHint')) + '</div>';
          moreBox.innerHTML = '';
          return;
        }
        var html = '';
        for (var i = 0; i < photos.length; i++) {
          var src = UI.safeUrl(photos[i].image);
          if (!src) continue;
          html += '<button type="button" class="photo-cell" data-full="' + UI.attr(src) + '" title="' + UI.attr(UI.timeAgo(photos[i].created)) + '">' +
            '<img src="' + UI.attr(src) + '" alt="" loading="lazy"></button>';
        }
        grid.insertAdjacentHTML('beforeend', html);
        bindCells();
        next = data.next || 0;
        moreBox.innerHTML = data.hasMore
          ? '<button type="button" class="load-more" id="ph-load">' + T('feed.loadMore') + '</button>'
          : '';
        var b = document.getElementById('ph-load');
        if (b) b.addEventListener('click', function () { load(true); });
      });
    }

    loadAlbums();
    load(false);

    function loadAlbums() {
      Api.request('GET', '/api/albums?user=' + encodeURIComponent(id), null, function (err, data) {
        var box = document.getElementById('album-list');
        if (!box) return;
        if (err) { box.innerHTML = '<div class="tiny muted">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
        var list = (data && data.albums) || [];
        var html = '';
        if (list.length) {
          html += '<div class="album-grid">';
          for (var i = 0; i < list.length; i++) {
            var a = list[i];
            var cover = UI.safeUrl(a.cover);
            html += '<a class="album-card" href="#/album/' + a.id + '">' +
              '<div class="album-cover">' + (cover
                ? '<img src="' + UI.attr(cover) + '" alt="" loading="lazy">'
                : UI.icon('folder-open')) +
              '<span class="album-count">' + a.photos + '</span></div>' +
              '<div class="album-name">' + UI.esc(a.name) + '</div></a>';
          }
          html += '</div>';
        } else {
          html += '<div class="tiny muted">' + (isSelf ? T('albums.noneOwn') : T('albums.none')) + '</div>';
        }
        box.innerHTML = html;
      });
    }

    var addBtn = document.getElementById('album-new');
    if (addBtn) addBtn.addEventListener('click', function () {
      albumModal(null, function () { App.views.photos(main, r); });
    });
  };

  // ------------------------------------------------------------- albums

  function albumModal(album, done) {
    var editing = !!album;
    UI.modal({
      title: editing ? T('albums.edit') : T('albums.new'),
      icon: 'folder-open',
      body: '<div class="field"><label>' + T('albums.name') + '</label>' +
        '<input class="input" id="al-name" maxlength="60" value="' + UI.attr(editing ? album.name : '') + '"></div>' +
        '<div class="field"><label>' + T('albums.description') + '</label>' +
        '<textarea class="textarea" id="al-desc" rows="3" maxlength="500">' +
        UI.esc(editing ? (album.description || '') : '') + '</textarea></div>',
      actions: [
        { label: T('common.cancel'), cls: 'btn-ghost' },
        {
          label: T('common.save'), cls: 'btn-primary', keepOpen: true,
          onClick: function (box, close) {
            var name = (document.getElementById('al-name') || {}).value || '';
            if (!name.replace(/\s/g, '')) { UI.toast(T('albums.needName'), 'err'); return false; }
            Api.request('POST', '/api/album/save', {
              id: editing ? album.id : 0,
              name: name,
              description: (document.getElementById('al-desc') || {}).value || ''
            }, function (err, data) {
              if (err) { UI.toast(Api.errorText(err), 'err'); return; }
              if (close) close();
              UI.toast(editing ? T('common.saved') : T('albums.created'), 'ok');
              SoundFX.play('success');
              if (done) done(data.album);
            });
            return false;
          }
        }
      ]
    });
  }

  views.album = function (main, r) {
    var id = Number(r.parts[1] || 0);
    var next = 0;
    main.innerHTML = '<div class="center" style="padding:20px">' + UI.spinner() + '</div>';
    if (!id) { main.innerHTML = '<div class="alert err">' + T('albums.notFound') + '</div>'; return; }

    function render() {
      Api.request('GET', '/api/album?id=' + id, null, function (err, data) {
        if (err) {
          main.innerHTML = '<div class="card"><div class="card-b"><div class="alert err">' +
            UI.esc(Api.errorText(err)) + '</div></div></div>';
          return;
        }
        var a = data.album;
        var owner = a.owner || {};
        var html = '<div class="card"><div class="card-h">' + UI.icon('folder-open') + ' ' + UI.esc(a.name) +
          '<span class="right"><a href="#/photos/' + owner.id + '">' + T('albums.back') + '</a></span></div>' +
          '<div class="card-b">' +
          '<div class="tiny muted">' + (owner.id ? '<a href="#/profile/' + owner.id + '">' +
            UI.esc(owner.displayName || owner.username) + '</a>' : '?') + ' · ' +
          T('albums.count', String(a.photos)) + ' · ' + UI.formatDate(a.created) + '</div>' +
          (a.description ? '<div class="album-desc">' + UI.nl2br(UI.esc(a.description)) + '</div>' : '') +
          (a.mine ? '<div class="album-actions">' +
            '<button class="btn btn-sm" id="al-edit">' + UI.icon('pen') + ' ' + T('common.edit') + '</button>' +
            '<button class="btn btn-sm btn-primary" id="al-add">' + UI.icon('plus') + ' ' + T('albums.addPhotos') + '</button>' +
            '<button class="btn btn-sm btn-danger" id="al-del">' + UI.icon('trash') + ' ' + T('common.delete') + '</button>' +
            '</div>' : '') +
          '</div>' +
          '<div class="card-b flush"><div class="photo-grid wide" id="al-grid"></div></div></div>' +
          '<div id="al-more"></div>';
        main.innerHTML = html;

        var grid = document.getElementById('al-grid');
        var more = document.getElementById('al-more');

        function cells() {
          var list = grid.querySelectorAll('.photo-cell');
          for (var i = 0; i < list.length; i++) {
            if (list[i].getAttribute('data-bound')) continue;
            list[i].setAttribute('data-bound', '1');
            list[i].addEventListener('click', function () { UI.imageModal(this.getAttribute('data-full')); });
            if (a.mine) {
              var cell = list[i];
              var btn = document.createElement('button');
              btn.type = 'button';
              btn.className = 'photo-remove';
              btn.title = T('albums.removeFrom');
              btn.innerHTML = UI.icon('xmark');
              btn.addEventListener('click', function (ev) {
                ev.stopPropagation();
                var postId = Number(this.parentNode.getAttribute('data-post'));
                Api.request('POST', '/api/album/assign', { post: postId, album: 0 }, function (e2) {
                  if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
                  UI.toast(T('albums.removed'), 'ok');
                  render();
                });
              });
              cell.appendChild(btn);
            }
          }
        }

        function paint(photos, append) {
          if (!append) grid.innerHTML = '';
          if (!photos.length && !append) {
            grid.innerHTML = '<div style="grid-column:1/-1">' +
              UI.empty('images', T('albums.empty'), a.mine ? T('albums.emptyHint') : '') + '</div>';
            return;
          }
          var h = '';
          for (var i = 0; i < photos.length; i++) {
            var src = UI.safeUrl(photos[i].image);
            if (!src) continue;
            h += '<button type="button" class="photo-cell" data-post="' + photos[i].id + '" data-full="' +
              UI.attr(src) + '" title="' + UI.attr(UI.timeAgo(photos[i].created)) + '">' +
              '<img src="' + UI.attr(src) + '" alt="" loading="lazy"></button>';
          }
          grid.insertAdjacentHTML('beforeend', h);
          cells();
          next = data.next || 0;
          more.innerHTML = data.hasMore
            ? '<button type="button" class="load-more" id="al-load">' + T('feed.loadMore') + '</button>' : '';
          var b = document.getElementById('al-load');
          if (b) b.addEventListener('click', function () {
            Api.request('GET', '/api/album?id=' + id + '&before=' + next, null, function (e2, d2) {
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              paint(d2.photos || [], true);
              if (!d2.hasMore) b.parentNode.removeChild(b);
            });
          });
        }

        paint(data.photos || [], false);

        var editBtn = document.getElementById('al-edit');
        if (editBtn) editBtn.addEventListener('click', function () { albumModal(a, render); });

        var delBtn = document.getElementById('al-del');
        if (delBtn) delBtn.addEventListener('click', function () {
          UI.confirm(T('albums.deleteTitle'), T('albums.deleteConfirm'), T('common.delete'), function () {
            Api.request('POST', '/api/album/delete', { id: a.id }, function (e2) {
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              UI.toast(T('albums.deleted'), 'ok');
              location.hash = '#/photos/' + owner.id;
            });
          }, true);
        });

        var addBtn = document.getElementById('al-add');
        if (addBtn) addBtn.addEventListener('click', function () { pickPhotos(a, render); });
      });
    }

    render();
  };

  /// <summary>Picks unfiled photos and drops them into the album.</summary>
  function pickPhotos(album, done) {
    Api.request('GET', '/api/album/unfiled?limit=48', null, function (err, data) {
      if (err) { UI.toast(Api.errorText(err), 'err'); return; }
      var photos = (data && data.photos) || [];
      if (!photos.length) { UI.toast(T('albums.noUnfiled'), 'info'); return; }

      var body = '<div class="tiny muted" style="margin-bottom:8px">' + T('albums.pickHint') + '</div>' +
        '<div class="photo-grid pick-grid" id="pick-grid">';
      for (var i = 0; i < photos.length; i++) {
        var src = UI.safeUrl(photos[i].image);
        if (!src) continue;
        body += '<button type="button" class="photo-cell pick-cell" data-post="' + photos[i].id + '">' +
          '<img src="' + UI.attr(src) + '" alt="" loading="lazy"></button>';
      }
      body += '</div>';

      UI.modal({
        title: T('albums.addPhotos'),
        icon: 'images',
        wide: true,
        body: body,
        actions: [
          { label: T('common.cancel'), cls: 'btn-ghost' },
          {
            label: T('albums.addSelected'), cls: 'btn-primary', keepOpen: true,
            onClick: function (box, close) {
              var picked = document.querySelectorAll('.pick-cell.selected');
              if (!picked.length) { UI.toast(T('albums.pickSome'), 'err'); return false; }
              var left = picked.length;
              for (var p = 0; p < picked.length; p++) {
                Api.request('POST', '/api/album/assign', {
                  post: Number(picked[p].getAttribute('data-post')), album: album.id
                }, function (e2) {
                  if (--left === 0) {
                    if (close) close();
                    UI.toast(T('albums.added'), 'ok');
                    SoundFX.play('success');
                    if (done) done();
                  }
                });
              }
              return false;
            }
          }
        ]
      });

      var cells = document.querySelectorAll('.pick-cell');
      for (var c = 0; c < cells.length; c++) {
        cells[c].addEventListener('click', function () {
          if (this.className.indexOf('selected') >= 0) this.className = 'photo-cell pick-cell';
          else this.className = 'photo-cell pick-cell selected';
        });
      }
    });
  }

  // ------------------------------------------------------------------- tags

  views.tag = function (main, r) {
    var tag = decodeURIComponent(r.parts[1] || '');
    var next = 0;
    main.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('hashtag') + ' <span id="tag-title">#' + UI.esc(tag) + '</span>' +
      '<span class="right"><a href="#/feed">' + UI.icon('house') + ' ' + T('nav.feed') + '</a></span></div>' +
      '<div class="card-b" id="tag-list"><div class="center" style="padding:22px">' + UI.spinner() + '</div></div></div>' +
      '<div id="tag-more"></div>';
    var list = document.getElementById('tag-list');
    var moreBox = document.getElementById('tag-more');

    function load(more) {
      var url = '/api/tag?tag=' + encodeURIComponent(tag) + '&limit=20' + (more && next ? '&before=' + encodeURIComponent(next) : '');
      if (more) moreBox.innerHTML = '<div class="center" style="padding:10px">' + UI.spinner() + '</div>';
      Api.request('GET', url, null, function (err, data) {
        if (err) {
          list.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>';
          moreBox.innerHTML = '';
          return;
        }
        var posts = data.posts || [];
        if (!more) list.innerHTML = '';
        if (!posts.length) {
          if (!more) list.innerHTML = UI.empty('hashtag', T('tag.empty'), T('tag.emptyHint'));
          moreBox.innerHTML = '';
          return;
        }
        var html = '';
        for (var i = 0; i < posts.length; i++) html += App.postHtml(posts[i]);
        list.insertAdjacentHTML('beforeend', html);
        App.bindPosts(list);
        next = data.next || 0;
        moreBox.innerHTML = data.hasMore
          ? '<button type="button" class="load-more" id="tag-load">' + T('feed.loadMore') + '</button>'
          : '';
        var b = document.getElementById('tag-load');
        if (b) b.addEventListener('click', function () { load(true); });
      });
    }

    load(false);
  };

  // ---------------------------------------------------------------- drafts

  views.drafts = function (main) {
    main.innerHTML = spinnerCard();
    Api.request('GET', '/api/drafts', null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var drafts = data.drafts || [];
      var scheduled = data.scheduled || [];

      var html = '<div class="card"><div class="card-h">' + UI.icon('file-pen') + ' ' + T('drafts.title') +
        '<span class="right tiny muted">' + drafts.length + '</span></div><div class="card-b">';
      if (!drafts.length) {
        html += UI.empty('file-pen', T('drafts.empty'), T('drafts.emptyHint'));
      } else {
        for (var i = 0; i < drafts.length; i++) {
          var d = drafts[i];
          var preview = String(d.body || '').replace(/\s+/g, ' ').trim();
          if (!preview && d.video) preview = d.video;
          if (!preview && d.pollQuestion) preview = d.pollQuestion;
          html += '<div class="draft-row" data-id="' + d.id + '">' +
            '<div class="draft-main"><div class="draft-text">' + UI.esc(preview.substring(0, 160)) + '</div>' +
            '<div class="tiny muted">' + UI.timeAgo(d.updated) +
            (d.pollQuestion ? ' · ' + UI.icon('square-poll-vertical') + ' ' + UI.esc(d.pollQuestion) : '') +
            (d.video ? ' · ' + UI.icon('video') : '') + '</div></div>' +
            '<div class="draft-actions">' +
            '<a class="btn btn-sm btn-primary" href="#/feed?draft=' + d.id + '">' + T('drafts.continue') + '</a>' +
            '<button type="button" class="btn btn-sm btn-danger draft-del" data-id="' + d.id + '">' + T('common.delete') + '</button>' +
            '</div></div>';
        }
      }
      html += '</div></div>';

      html += '<div class="card"><div class="card-h">' + UI.icon('clock') + ' ' + T('drafts.scheduled') +
        '<span class="right tiny muted">' + scheduled.length + '</span></div><div class="card-b">';
      if (!scheduled.length) {
        html += UI.empty('clock', T('drafts.noScheduled'), T('drafts.noScheduledHint'));
      } else {
        for (var j = 0; j < scheduled.length; j++) {
          var p = scheduled[j];
          var body = String(p.body || '').replace(/\s+/g, ' ').trim();
          html += '<div class="draft-row" data-post="' + p.id + '">' +
            '<div class="draft-main"><div class="draft-text">' + UI.esc(body.substring(0, 160) || T('messages.photo')) + '</div>' +
            '<div class="tiny muted">' + UI.icon('clock') + ' ' + T('drafts.publishesAt') + ' ' +
            UI.formatDate(p.scheduledFor, true) + '</div></div>' +
            '<div class="draft-actions">' +
            '<button type="button" class="btn btn-sm btn-danger draft-cancel" data-id="' + p.id + '">' + T('common.cancel') + '</button>' +
            '</div></div>';
        }
      }
      html += '</div></div>';

      main.innerHTML = html;

      var dels = main.querySelectorAll('.draft-del');
      for (var k = 0; k < dels.length; k++) {
        dels[k].addEventListener('click', function () {
          var id = this.getAttribute('data-id');
          var btn = this;
          UI.confirm(T('common.delete'), T('drafts.deleteConfirm'), T('common.delete'), function () {
            btn.disabled = true;
            Api.request('POST', '/api/drafts/delete', { id: Number(id) }, function (e2) {
              btn.disabled = false;
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              UI.toast(T('drafts.deleted'), 'ok');
              App.route();
            });
          }, true);
        });
      }

      var cancels = main.querySelectorAll('.draft-cancel');
      for (var c = 0; c < cancels.length; c++) {
        cancels[c].addEventListener('click', function () {
          var id = this.getAttribute('data-id');
          var btn = this;
          UI.confirm(T('common.cancel'), T('drafts.cancelConfirm'), T('common.cancel'), function () {
            btn.disabled = true;
            Api.request('POST', '/api/post/delete', { id: Number(id) }, function (e2) {
              btn.disabled = false;
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              UI.toast(T('drafts.cancelled'), 'ok');
              App.route();
            });
          }, true);
        });
      }
    });
  };

  /// <summary>
  /// The per-area privacy switches. Every scope is "all / friends / nobody" and the
  /// default is "all", so an untouched account behaves exactly as before.
  /// </summary>
  function privacyBlock(u) {
    var prefs = u.privacyPrefs || {};
    var scopes = ['write', 'call', 'wall', 'gifts', 'albums', 'friends'];
    var html = '<div class="settings-block"><h3>' + T('settings.privacyDetail') + '</h3>' +
      '<div class="hint" style="margin-bottom:8px">' + T('settings.privacyDetailHint') + '</div>';
    for (var i = 0; i < scopes.length; i++) {
      var key = scopes[i];
      var value = prefs[key] || 'all';
      html += '<div class="field"><label>' + T('privacy.scope.' + key) + '</label>' +
        '<select class="select" data-privacy="' + key + '">' +
        '<option value="all"' + (value === 'all' ? ' selected' : '') + '>' + T('privacy.all') + '</option>' +
        '<option value="friends"' + (value === 'friends' ? ' selected' : '') + '>' + T('privacy.friends') + '</option>' +
        '<option value="nobody"' + (value === 'nobody' ? ' selected' : '') + '>' + T('privacy.nobody') + '</option>' +
        '</select></div>';
    }
    return html + '</div>';
  }

  // ---------------------------------------------------------- media library

  function mediaView(kind) {
    return function (main) {
      var isVideo = kind === 'video';
      var maxKb = (state.site && (isVideo ? state.site.maxVideoKB : state.site.maxAudioKB)) || (isVideo ? 5120 : 4096);
      var maxFiles = (state.site && (isVideo ? state.site.maxVideoFiles : state.site.maxAudioFiles)) || 100;
      var items = [];

      var title = isVideo ? T('media.videoTitle') : T('media.musicTitle');
      var iconName = isVideo ? 'film' : 'music';
      // "mine" is the default: the page used to say "my library" while showing
      // everybody's files, which is exactly as confusing as it sounds. A guest
      // has no library of their own, so they only ever see the shared shelf.
      var guest = !!state.guest;
      var scope = (App.qs('scope') === 'all' || guest) ? 'all' : 'mine';
      var me = state.user || {};

      main.innerHTML = '<div class="card"><div class="card-h">' + UI.icon(iconName) + ' ' + title +
        (guest ? '' : '<span class="right"><button class="btn btn-xs btn-primary" id="media-upload">' +
        UI.icon('upload') + ' ' + T('media.upload') + '</button></span>') + '</div>' +
        (guest ? '' : '<div class="card-b" style="padding:8px 10px 0"><div class="feed-tabs" style="margin:0">' +
        '<a class="tab2' + (scope === 'mine' ? ' active' : '') + '" href="#/' +
          (isVideo ? 'video' : 'music') + '">' + T('media.mine') + '</a>' +
        '<a class="tab2' + (scope === 'all' ? ' active' : '') + '" href="#/' +
          (isVideo ? 'video' : 'music') + '?scope=all">' + T('media.everyone') + '</a>' +
        '</div></div>') +
        '<div class="card-b">' +
        (guest ? '' : '<div class="tiny muted" style="margin-bottom:8px">' +
          UI.esc(T('media.hint', maxKb, maxFiles)) + '</div>' +
          '<input type="file" id="media-file" class="hidden" accept="' +
          (isVideo ? 'video/mp4,video/webm,video/quicktime,video/ogg' : 'audio/mpeg,audio/mp4,audio/ogg,audio/wav,audio/flac,audio/aac,audio/webm') + '">') +
        '<div id="media-list"><div class="center" style="padding:20px">' + UI.spinner() + '</div></div></div></div>';

      if (!guest) main.insertAdjacentHTML('beforeend',
        '<div class="card"><div class="card-h">' + UI.icon('list') + ' ' + T('playlists.title') +
        '<span class="right"><button class="btn btn-xs" id="playlist-new">' + UI.icon('plus') + ' ' +
        T('playlists.create') + '</button></span></div><div class="card-b" id="playlist-list">' +
        '<div class="tiny muted">' + T('playlists.hint') + '</div></div></div>');

      var list = document.getElementById('media-list');
      var fileInput = document.getElementById('media-file');
      var uploadBtn = document.getElementById('media-upload');
      var playlists = [];

      function loadPlaylists() {
        if (guest) return;
        Api.request('GET', '/api/playlists', null, function (err, data) {
          var box = document.getElementById('playlist-list');
          if (!box) return;
          if (err) { box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
          playlists = (data && data.playlists) || [];
          if (!playlists.length) {
            box.innerHTML = '<div class="tiny muted">' + T('playlists.empty') + '</div>';
            return;
          }
          var html = '';
          for (var i = 0; i < playlists.length; i++) {
            var p = playlists[i];
            html += '<div class="playlist-row" data-id="' + p.id + '">' +
              '<button type="button" class="playlist-open" data-id="' + p.id + '">' + UI.icon('list') +
              ' <b>' + UI.esc(p.name) + '</b> <span class="tiny muted">' + T('playlists.count', p.count) + '</span></button>' +
              '<button type="button" class="btn btn-xs btn-danger playlist-del" data-id="' + p.id + '">' +
              T('common.delete') + '</button></div>';
          }
          box.innerHTML = html;
          var opens = box.querySelectorAll('.playlist-open');
          for (var k = 0; k < opens.length; k++) {
            opens[k].addEventListener('click', function () { openPlaylist(this.getAttribute('data-id')); });
          }
          var dels = box.querySelectorAll('.playlist-del');
          for (var d = 0; d < dels.length; d++) {
            dels[d].addEventListener('click', function () {
              var id = this.getAttribute('data-id');
              var btn = this;
              UI.confirm(T('common.delete'), T('playlists.deleteConfirm'), T('common.delete'), function () {
                btn.disabled = true;
                Api.request('POST', '/api/playlist/delete', { id: Number(id) }, function (e2) {
                  btn.disabled = false;
                  if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
                  UI.toast(T('playlists.deleted'), 'ok');
                  loadPlaylists();
                });
              }, true);
            });
          }
        });
      }

      function openPlaylist(id) {
        Api.request('GET', '/api/playlist?id=' + encodeURIComponent(id), null, function (err, data) {
          if (err) { UI.toast(Api.errorText(err), 'err'); return; }
          var items = (data && data.items) || [];
          var body = '';
          if (!items.length) body = '<div class="tiny muted">' + T('playlists.emptyItems') + '</div>';
          else {
            body = '<div class="media-list">';
            for (var i = 0; i < items.length; i++) {
              var m = items[i];
              body += '<div class="media-row"><div class="media-main">' +
                '<div class="media-title">' + UI.esc(m.title || T('media.untitled')) +
                (m.artist ? ' <span class="media-artist">— ' + UI.esc(m.artist) + '</span>' : '') + '</div>' +
                '<div class="media-player">' +
                (m.kind === 'video'
                  ? '<video controls preload="metadata" src="' + UI.attr(UI.safeUrl(m.url)) + '"></video>'
                  : '<audio controls preload="metadata" src="' + UI.attr(UI.safeUrl(m.url)) + '"></audio>') +
                '</div></div>' +
                '<button type="button" class="btn btn-xs playlist-remove" data-playlist="' + id +
                '" data-media="' + m.id + '">' + UI.icon('xmark') + '</button></div>';
            }
            body += '</div>';
          }
          UI.modal({ title: UI.esc(data.name || T('playlists.title')), icon: 'list', wide: true, body: body,
            actions: [{ label: T('common.close'), cls: 'btn-primary' }] });
          var boxes = document.querySelectorAll('.modal');
          var box = boxes[boxes.length - 1];
          if (!box) return;
          var rm = box.querySelectorAll('.playlist-remove');
          for (var r = 0; r < rm.length; r++) {
            rm[r].addEventListener('click', function () {
              var self = this;
              Api.request('POST', '/api/playlist/item', {
                id: Number(self.getAttribute('data-playlist')),
                media: Number(self.getAttribute('data-media')),
                add: false
              }, function (e2) {
                if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
                var row = self;
                while (row && row.className.indexOf('media-row') < 0) row = row.parentNode;
                if (row && row.parentNode) row.parentNode.removeChild(row);
                loadPlaylists();
              });
            });
          }
        });
      }

      function addToPlaylist(mediaId) {
        if (!playlists.length) { createPlaylist(mediaId); return; }
        var body = '<div class="tiny muted" style="margin-bottom:8px">' + T('playlists.pick') + '</div>';
        for (var i = 0; i < playlists.length; i++) {
          body += '<button type="button" class="fwd-item pl-pick" data-id="' + playlists[i].id + '">' +
            UI.icon('list') + '<span class="name">' + UI.esc(playlists[i].name) + '</span></button>';
        }
        body += '<button type="button" class="fwd-item pl-new">' + UI.icon('plus') +
          '<span class="name">' + T('playlists.create') + '</span></button>';
        var close = UI.modal({ title: T('playlists.addTo'), icon: 'list', body: body,
          actions: [{ label: T('common.cancel'), cls: 'btn-ghost' }] });
        var boxes = document.querySelectorAll('.modal');
        var box = boxes[boxes.length - 1];
        if (!box) return;
        var picks = box.querySelectorAll('.pl-pick');
        for (var p = 0; p < picks.length; p++) {
          picks[p].addEventListener('click', function () {
            var id = Number(this.getAttribute('data-id'));
            Api.request('POST', '/api/playlist/item', { id: id, media: Number(mediaId), add: true }, function (e2) {
              if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
              UI.toast(T('playlists.added'), 'ok');
              if (close) close();
              loadPlaylists();
            });
          });
        }
        var fresh = box.querySelector('.pl-new');
        if (fresh) fresh.addEventListener('click', function () {
          if (close) close();
          createPlaylist(mediaId);
        });
      }

      function createPlaylist(mediaId) {
        var body = '<div class="field"><label>' + T('playlists.name') + '</label>' +
          '<input class="input" id="pl-name" maxlength="80" placeholder="' + UI.attr(T('playlists.namePlaceholder')) + '"></div>';
        var close = UI.modal({
          title: T('playlists.create'), icon: 'list', body: body,
          actions: [
            { label: T('common.cancel'), cls: 'btn-ghost' },
            {
              label: T('common.create'), cls: 'btn-primary', onClick: function (box) {
                var name = box.querySelector('#pl-name').value.trim();
                if (!name) { UI.toast(T('playlists.name'), 'err'); return false; }
                Api.request('POST', '/api/playlist/save', { name: name }, function (err, data) {
                  if (err) { UI.toast(Api.errorText(err), 'err'); return; }
                  if (!mediaId) { UI.toast(T('playlists.created'), 'ok'); loadPlaylists(); return; }
                  Api.request('POST', '/api/playlist/item', { id: data.id, media: Number(mediaId), add: true }, function (e2) {
                    if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
                    UI.toast(T('playlists.added'), 'ok');
                    loadPlaylists();
                  });
                });
              }
            }
          ]
        });
      }

      var newBtn = document.getElementById('playlist-new');
      if (newBtn) newBtn.addEventListener('click', function () { createPlaylist(0); });

      function render() {
        if (!items.length) {
          list.innerHTML = UI.empty(iconName, isVideo ? T('media.emptyVideo') : T('media.emptyMusic'),
            T('media.emptyHint'));
          return;
        }
        var html = '<div class="media-list">';
        for (var i = 0; i < items.length; i++) {
          var m = items[i];
          html += '<div class="media-row" data-id="' + m.id + '">' +
            '<div class="media-main">' +
            '<div class="media-title">' + UI.esc(m.title || T('media.untitled')) +
            (m.artist ? ' <span class="media-artist">— ' + UI.esc(m.artist) + '</span>' : '') +
            (scope === 'all' && !m.mine && m.ownerName ? ' <span class="tiny muted">· ' + UI.esc(m.ownerName) + '</span>' : '') + '</div>' +
            '<div class="tiny muted">' + UI.bytes(m.size || 0) +
            (m.duration ? ' · ' + fmtSec(m.duration) : '') + ' · ' + UI.timeAgo(m.created) + '</div>' +
            (m.description ? '<div class="media-desc tiny">' + UI.nl2br(UI.esc(m.description)) + '</div>' : '') +
            '<div class="media-player">' +
            (m.kind === 'video'
              ? '<video controls preload="metadata" src="' + UI.attr(UI.safeUrl(m.url)) + '"></video>'
              : '<audio controls preload="metadata" src="' + UI.attr(UI.safeUrl(m.url)) + '"></audio>') +
            '</div></div>' +
            (guest ? '' :
            '<div class="media-actions">' +
            '<button type="button" class="btn btn-xs media-pl" data-id="' + m.id + '" title="' +
              UI.attr(T('playlists.addTo')) + '">' + UI.icon('plus') + '</button>' +
            (m.mine
              ? '<button type="button" class="btn btn-xs media-edit" data-id="' + m.id + '" title="' +
                UI.attr(T('common.edit')) + '">' + UI.icon('pen') + '</button>' +
                '<button type="button" class="btn btn-xs btn-danger media-del" data-id="' + m.id + '">' +
                T('common.delete') + '</button>'
              : '<button type="button" class="btn btn-xs media-save" data-id="' + m.id + '">' +
                UI.icon('download') + ' ' + T('media.saveMine') + '</button>') +
            '</div>') + '</div>';
        }
        list.innerHTML = html + '</div>';

        var edits = list.querySelectorAll('.media-edit');
        for (var ed = 0; ed < edits.length; ed++) {
          edits[ed].addEventListener('click', function () {
            var id = Number(this.getAttribute('data-id'));
            var item = null;
            for (var q = 0; q < items.length; q++) if (Number(items[q].id) === id) item = items[q];
            if (!item) return;
            mediaEditModal(item, load);
          });
        }

        var dels = list.querySelectorAll('.media-del');
        for (var d = 0; d < dels.length; d++) {
          dels[d].addEventListener('click', function () {
            var id = this.getAttribute('data-id');
            var btn = this;
            UI.confirm(T('common.delete'), T('media.deleteConfirm'), T('common.delete'), function () {
              btn.disabled = true;
              Api.request('POST', '/api/media/delete', { id: Number(id) }, function (err) {
                btn.disabled = false;
                if (err) { UI.toast(Api.errorText(err), 'err'); return; }
                UI.toast(T('media.deleted'), 'ok');
                load();
              });
            }, true);
          });
        }

        var saves = list.querySelectorAll('.media-save');
        for (var s = 0; s < saves.length; s++) {
          saves[s].addEventListener('click', function () {
            var id = this.getAttribute('data-id');
            var btn = this;
            btn.disabled = true;
            Api.request('POST', '/api/media/save', { id: Number(id) }, function (err) {
              btn.disabled = false;
              if (err) { UI.toast(Api.errorText(err), 'err'); return; }
              UI.toast(T('media.savedMine'), 'ok');
              SoundFX.play('success');
              load();
            });
          });
        }

        var pls = list.querySelectorAll('.media-pl');
        for (var q = 0; q < pls.length; q++) {
          pls[q].addEventListener('click', function () { addToPlaylist(this.getAttribute('data-id')); });
        }
      }

      function load() {
        var url = '/api/media?kind=' + kind;
        // "mine" must ask for this account explicitly: without `user` the server
        // returns the shared shelf of everybody
        if (scope !== 'all' && me.id) url += '&user=' + encodeURIComponent(me.id);
        Api.request('GET', url, null, function (err, data) {
          if (err) { list.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
          items = (data && data.items) || [];
          render();
        });
      }

      function readDuration(file, dataUrl, cb) {
        var done = false;
        function finish(sec) {
          if (done) return;
          done = true;
          cb(sec);
        }
        try {
          var el = document.createElement(isVideo ? 'video' : 'audio');
          el.preload = 'metadata';
          el.onloadedmetadata = function () {
            finish(isFinite(el.duration) ? Math.round(el.duration) : 0);
          };
          el.onerror = function () { finish(0); };
          el.src = dataUrl;
          // never leave a stuck upload if the metadata never arrives
          setTimeout(function () { finish(0); }, 4000);
        } catch (e) { finish(0); }
      }

      if (uploadBtn) uploadBtn.addEventListener('click', function () { if (fileInput) fileInput.click(); });
      if (fileInput) fileInput.addEventListener('change', function () {
        var f = fileInput.files && fileInput.files[0];
        if (!f) return;
        if (f.size > maxKb * 1024) {
          UI.toast(T('media.tooLarge', maxKb), 'err');
          fileInput.value = '';
          return;
        }
        uploadBtn.disabled = true;
        uploadBtn.innerHTML = UI.spinner() + ' ' + T('media.uploading');
        var reader = new FileReader();
        reader.onload = function () {
          var dataUrl = String(reader.result || '');
          readDuration(f, dataUrl, function (sec) {
            Api.request('POST', '/api/media/upload', {
              kind: kind,
              fileName: f.name,
              data: dataUrl,
              title: f.name.replace(/\.[^.]+$/, ''),
              duration: sec
            }, function (err) {
              uploadBtn.disabled = false;
              uploadBtn.innerHTML = UI.icon('upload') + ' ' + T('media.upload');
              fileInput.value = '';
              if (err) { UI.toast(Api.errorText(err), 'err'); return; }
              UI.toast(T('media.uploaded'), 'ok');
              SoundFX.play('success');
              load();
            });
          });
        };
        reader.onerror = function () {
          uploadBtn.disabled = false;
          uploadBtn.innerHTML = UI.icon('upload') + ' ' + T('media.upload');
          UI.toast(T('errors.generic'), 'err');
        };
        reader.readAsDataURL(f);
      });

      load();
      loadPlaylists();
    };
  }

  /// <summary>
  /// Renames a track or a clip. Audio keeps a title and an artist; a clip also has
  /// a description, which is what the video shelf shows under the player.
  /// </summary>
  function mediaEditModal(item, done) {
    var isVideo = item.kind === 'video';
    var body = '<div class="field"><label>' + T('media.title') + '</label>' +
      '<input class="input" id="me-title" maxlength="120" value="' + UI.attr(item.title || '') + '"></div>' +
      (isVideo ? '' : '<div class="field"><label>' + T('media.artist') + '</label>' +
        '<input class="input" id="me-artist" maxlength="120" value="' + UI.attr(item.artist || '') + '"></div>') +
      '<div class="field"><label>' + T('media.description') + '</label>' +
      '<textarea class="textarea" id="me-desc" rows="4" maxlength="2000">' +
      UI.esc(item.description || '') + '</textarea></div>';

    UI.modal({
      title: T('media.edit'),
      icon: 'pen',
      body: body,
      actions: [
        { label: T('common.cancel'), cls: 'btn-ghost' },
        {
          label: T('common.save'), cls: 'btn-primary', keepOpen: true,
          onClick: function (box, close) {
            var payload = {
              id: item.id,
              title: (document.getElementById('me-title') || {}).value || '',
              description: (document.getElementById('me-desc') || {}).value || ''
            };
            if (!isVideo) payload.artist = (document.getElementById('me-artist') || {}).value || '';
            Api.request('POST', '/api/media/edit', payload, function (err) {
              if (err) { UI.toast(Api.errorText(err), 'err'); return; }
              if (close) close();
              UI.toast(T('common.saved'), 'ok');
              SoundFX.play('success');
              if (done) done();
            });
            return false;
          }
        }
      ]
    });
  }

  views.music = mediaView('audio');
  views.video = mediaView('video');

  // -------------------------------------------------------------- settings

  views.settings = function (main, r) {
    main.innerHTML = spinnerCard();
    Api.request('GET', '/api/settings', null, function (err, data) {
      if (err) { main.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var u = data.user;
      var themes = (state.site && state.site.themes) || ['light', 'dark', 'oled'];
      var langs = (state.site && state.site.languages) || ['ru', 'en', 'uk', 'lt'];
      var themeHtml = '';
      for (var i = 0; i < themes.length; i++) {
        themeHtml += '<button type="button" class="theme-dot ' + themes[i] + (UI.getTheme() === themes[i] ? ' active' : '') + '" data-theme-pick="' + themes[i] + '"><span class="sw"></span>' + T('theme.' + themes[i]) + '</button>';
      }
      // templates: the skin changes palette and shape, never the markup.
      // Rendered as a grouped, scrollable list - fifteen tiles is a wall.
      var skinLocked = !!(state.site && state.site.skinLocked);
      var canPickSkin = !skinLocked || (state.user && (state.user.role === 'admin' || state.user.role === 'moderator'));
      var currentSkin = UI.getSkin();
      var skinHtml = '<div class="skin-list" id="skin-list" role="listbox" aria-label="' + UI.attr(T('settings.skin')) + '">';
      var groups = UI.skinGroups();
      for (var gi = 0; gi < groups.length; gi++) {
        var g = groups[gi];
        skinHtml += '<div class="skin-group-h">' + UI.esc(T('skinGroup.' + g.key)) + '</div>';
        for (var si = 0; si < g.skins.length; si++) {
          var sid = g.skins[si];
          var on = currentSkin === sid;
          skinHtml += '<button type="button" class="skin-row' + (on ? ' active' : '') + '"' +
            (canPickSkin ? '' : ' disabled') +
            ' role="option" aria-selected="' + (on ? 'true' : 'false') + '"' +
            ' data-skin="' + sid + '" data-skin-pick="' + sid + '">' +
            '<span class="sw"></span>' +
            '<span class="txt"><span class="nm">' + UI.esc(T('skin.' + sid)) + '</span>' +
            '<span class="ds">' + UI.esc(T('skinDesc.' + sid)) + '</span></span>' +
            '<i class="fa-solid fa-check tick"></i>' +
            '</button>';
        }
      }
      skinHtml += '</div>';
      // the atmosphere layer: one choice, independent of the template
      var effects = UI.effectList();
      var fxHtml = '';
      for (var fi = 0; fi < effects.length; fi++) {
        fxHtml += '<option value="' + effects[fi] + '"' +
          (UI.getEffect() === effects[fi] ? ' selected' : '') + '>' +
          T('fx.' + effects[fi]) + '</option>';
      }
      var langHtml = '';
      for (var j = 0; j < langs.length; j++) {
        langHtml += '<option value="' + langs[j] + '"' + (I18N.getLang() === langs[j] ? ' selected' : '') + '>' + T('lang.' + langs[j]) + '</option>';
      }
      // font sets: a third axis, so the look, the atmosphere and the typeface can
      // all be chosen independently
      var fonts = UI.fontList();
      var currentFont = UI.getFont();
      var fontHtml = '<div class="font-list" id="font-list" role="listbox" aria-label="' + UI.attr(T('settings.font')) + '">';
      for (var fj = 0; fj < fonts.length; fj++) {
        var fid = fonts[fj];
        var fOn = currentFont === fid;
        fontHtml += '<button type="button" class="font-row' + (fOn ? ' active' : '') + '"' +
          ' role="option" aria-selected="' + (fOn ? 'true' : 'false') + '"' +
          ' data-font="' + fid + '" data-font-pick="' + fid + '">' +
          '<span class="spec">Ag</span>' +
          '<span class="txt"><span class="nm">' + UI.esc(T('font.' + fid)) + '</span>' +
          '<span class="ds">' + UI.esc(T('fontDesc.' + fid)) + '</span></span>' +
          '<i class="fa-solid fa-check tick"></i></button>';
      }
      fontHtml += '</div>';
      // sound packs: "theme" follows the template, the rest are standalone sets
      var packs = SoundFX.packs ? SoundFX.packs() : ['theme'];
      var currentPack = SoundFX.getPack ? SoundFX.getPack() : 'theme';
      var packHtml = '';
      for (var pk = 0; pk < packs.length; pk++) {
        packHtml += '<option value="' + packs[pk] + '"' +
          (currentPack === packs[pk] ? ' selected' : '') + '>' + T('pack.' + packs[pk]) + '</option>';
      }
      var ev = SoundFX.getEvents();
      var events = ['click', 'post', 'like', 'comment', 'message', 'notification', 'friend', 'login', 'error', 'success', 'theme'];
      var evHtml = '';
      for (var k = 0; k < events.length; k++) {
        evHtml += '<label class="check"><input type="checkbox" data-sound-event="' + events[k] + '"' + (ev[events[k]] !== false ? ' checked' : '') + '> <span>' + T('sound.' + events[k]) + '</span></label>';
      }

      // notification preferences: unchecked = muted on the server
      var mutedTypes = String(u.notifyMute || '').split(',');
      var notifTypes = [
        ['like', 'notify.like'], ['comment', 'notify.comment'], ['friend', 'notify.friend'],
        ['message', 'notify.message'], ['wall', 'notify.wall'], ['group', 'notify.group'],
        ['mention', 'notify.mention'], ['badge', 'notify.badge'],
        ['reaction', 'notify.reaction'], ['repost', 'notify.repost'], ['gift', 'notify.gift']
      ];
      var notifHtml = '';
      for (var nti = 0; nti < notifTypes.length; nti++) {
        var nt = notifTypes[nti][0];
        notifHtml += '<label class="check"><input type="checkbox" data-notify-type="' + nt + '"' +
          (mutedTypes.indexOf(nt) < 0 ? ' checked' : '') + '> <span>' + T(notifTypes[nti][1]) + '</span></label>';
      }
      var desktopOn = false;
      try {
        desktopOn = localStorage.getItem('social.desktop') === '1' &&
          !!window.Notification && Notification.permission === 'granted';
      } catch (e) { }

      var html = '<div class="card"><div class="card-h">' + UI.icon('gear') + ' ' + T('settings.title') + '</div><div class="card-b">';
      // Settings are grouped into tabs: five panels of two or three blocks each
      // is far easier to scan than one long two-column wall, and on a narrow
      // screen the second column used to be squeezed to nothing.
      var pProfile = '', pLook = '', pNotify = '', pPrivacy = '', pAccount = '';

      pProfile += '<div class="settings-block"><h3>' + T('settings.profile') + '</h3>' +
        '<div class="field"><label>' + T('settings.avatar') + '</label><div style="display:flex;gap:10px;align-items:center">' +
        UI.avatar(u, 64, false) + '<div><button type="button" class="btn btn-sm" id="avatar-btn">' + T('settings.uploadAvatar') + '</button>' +
        '<input type="file" id="avatar-file" class="hidden" accept="image/png,image/jpeg,image/gif,image/webp">' +
        '<div class="hint">' + T('settings.avatarHint', state.site.maxAvatarKB || 512) + '</div></div></div></div>' +
        '<div class="field"><label>' + T('auth.displayName') + '</label><input class="input" id="s-name" maxlength="40" value="' + UI.attr(u.displayName) + '"></div>' +
        '<div class="field"><label>' + T('settings.status') + '</label><input class="input" id="s-status" maxlength="' + (state.site.maxStatusLength || 140) + '" value="' + UI.attr(u.status || '') + '"></div>' +
        '<div class="field"><label>' + T('settings.bio') + '</label><textarea class="textarea" id="s-bio" maxlength="' + (state.site.maxBioLength || 2000) + '">' + UI.esc(u.bio || '') + '</textarea></div>' +
        '<div class="inline-fields"><div class="field"><label>' + T('settings.city') + '</label><input class="input" id="s-city" value="' + UI.attr(u.city || '') + '"></div>' +
        '<div class="field"><label>' + T('settings.country') + '</label><input class="input" id="s-country" value="' + UI.attr(u.country || '') + '"></div></div>' +
        '<div class="inline-fields"><div class="field"><label>' + T('settings.birthday') + '</label><input class="input" id="s-birthday" type="date" value="' + UI.attr(u.birthday || '') + '"></div>' +
        '<div class="field"><label>' + T('settings.gender') + '</label><select class="select" id="s-gender">' +
        '<option value=""' + (!u.gender ? ' selected' : '') + '>' + T('common.none') + '</option>' +
        '<option value="m"' + (u.gender === 'm' ? ' selected' : '') + '>' + T('profile.male') + '</option>' +
        '<option value="f"' + (u.gender === 'f' ? ' selected' : '') + '>' + T('profile.female') + '</option>' +
        '<option value="other"' + (u.gender === 'other' ? ' selected' : '') + '>' + T('profile.other') + '</option></select></div></div>' +
        '<div class="field"><label>' + T('settings.website') + '</label><input class="input" id="s-website" value="' + UI.attr(u.website || '') + '" placeholder="https://"></div>' +
        '<div class="field"><label>' + T('settings.email') + '</label><input class="input" id="s-email" type="email" value="' + UI.attr(u.email || '') + '"></div>' +
        '<button class="btn btn-primary" id="save-profile">' + UI.icon('floppy-disk') + ' ' + T('settings.save') + '</button></div>';

      pProfile += '<div class="settings-block"><h3>' + T('settings.interests') + '</h3>' +
        '<div class="hint" style="margin-bottom:8px">' + T('settings.interestsHint') + '</div>' +
        '<div class="field"><label>' + UI.icon('gamepad') + ' ' + T('profile.favGames') + '</label><input class="input" id="s-favgames" maxlength="200" value="' + UI.attr(u.favGames || '') + '"></div>' +
        '<div class="field"><label>' + UI.icon('film') + ' ' + T('profile.favMovies') + '</label><input class="input" id="s-favmovies" maxlength="200" value="' + UI.attr(u.favMovies || '') + '"></div>' +
        '<div class="field"><label>' + UI.icon('music') + ' ' + T('profile.favMusic') + '</label><input class="input" id="s-favmusic" maxlength="200" value="' + UI.attr(u.favMusic || '') + '"></div>' +
        '<div class="field"><label>' + UI.icon('book') + ' ' + T('profile.favBooks') + '</label><input class="input" id="s-favbooks" maxlength="200" value="' + UI.attr(u.favBooks || '') + '"></div>' +
        '<div class="field"><label>' + UI.icon('face-smile') + ' ' + T('profile.mood') + '</label><select class="select" id="s-mood">' +
        '<option value=""' + (!u.mood ? ' selected' : '') + '>' + T('common.none') + '</option>' +
        '<option value="happy"' + (u.mood === 'happy' ? ' selected' : '') + '>' + T('mood.happy') + '</option>' +
        '<option value="sad"' + (u.mood === 'sad' ? ' selected' : '') + '>' + T('mood.sad') + '</option>' +
        '<option value="neutral"' + (u.mood === 'neutral' ? ' selected' : '') + '>' + T('mood.neutral') + '</option>' +
        '</select></div>' +
        '<button class="btn btn-primary" id="save-interests">' + UI.icon('floppy-disk') + ' ' + T('settings.save') + '</button></div>';

      pLook += '<div class="settings-block"><h3>' + T('settings.appearance') + '</h3>' +
        '<div class="field"><label>' + T('settings.theme') + '</label><div class="theme-picker">' + themeHtml + '</div></div>' +
        '<div class="field"><label>' + T('settings.skin') + '</label>' +
        skinHtml +
        '<div class="hint">' + T(skinLocked && !canPickSkin ? 'settings.skinLocked' : 'settings.skinHint') + '</div></div>' +
        '<div class="field"><label>' + T('settings.effect') + '</label>' +
        '<select class="select" id="s-effect"' + (state.site && state.site.effectsEnabled === false ? ' disabled' : '') + '>' + fxHtml + '</select>' +
        '<div class="hint">' + T('settings.effectHint') + '</div></div>' +
        '<div class="field"><label>' + T('settings.language') + '</label><select class="select" id="s-lang">' + langHtml + '</select></div>' +
        '</div>';

      // the font sets get their own block: two tall lists side by side is the only
      // way both fit without a scrollbar inside a scrollbar
      pLook += '<div class="settings-block"><h3>' + T('settings.font') + '</h3>' +
        fontHtml +
        '<div class="hint">' + T('settings.fontHint') + '</div>' +
        '</div>';

      // sounds sit BELOW both, full width: squeezed into a half column the pack
      // description and the event grid both wrapped into an unreadable stack
      pLook += '<div class="settings-block wide"><h3>' + T('settings.sound') + '</h3>' +
        '<div class="sound-cols">' +
        '<div>' +
        '<label class="check" style="margin-bottom:6px"><input type="checkbox" id="s-sound"' + (SoundFX.isEnabled() ? ' checked' : '') + '> <span>' + T('settings.soundOn') + '</span></label>' +
        '<input type="range" class="range" id="s-volume" min="0" max="1" step="0.05" value="' + SoundFX.getVolume() + '">' +
        '<div class="hint">' + T('settings.volume') + '</div>' +
        '<div class="field" style="margin-top:10px"><label>' + T('settings.soundPack') + '</label>' +
        '<select class="select" id="s-pack">' + packHtml + '</select>' +
        '<div class="hint">' + T('settings.soundPackHint') + '</div></div>' +
        '<button type="button" class="btn btn-sm" id="sound-test">' + UI.icon('play') + ' ' + T('settings.soundTest') + '</button>' +
        '</div>' +
        '<div><label class="tiny muted" style="display:block;margin-bottom:6px">' + T('settings.events') + '</label>' +
        '<div class="sound-events">' + evHtml + '</div></div>' +
        '</div>' +
        '</div>';

      // ---- privacy: who may do what, plus the per-area matrix
      pPrivacy += '<div class="settings-block"><h3>' + T('settings.privacy') + '</h3>' +
        '<div class="field"><label>' + T('settings.profileVisibility') + '</label><select class="select" id="s-privacy">' +
        '<option value="public"' + (u.privacy === 'public' ? ' selected' : '') + '>' + T('feed.public') + '</option>' +
        '<option value="friends"' + (u.privacy === 'friends' ? ' selected' : '') + '>' + T('feed.friendsOnly') + '</option>' +
        '<option value="private"' + (u.privacy === 'private' ? ' selected' : '') + '>' + T('feed.private') + '</option></select></div>' +
        '<label class="check"><input type="checkbox" id="s-hide"' + (u.hideOnline ? ' checked' : '') + '> <span>' + T('settings.hideOnline') + '</span></label>' +
        '</div>';
      pPrivacy += privacyBlock(u);

      pNotify += '<div class="settings-block"><h3>' + T('settings.notifications') + '</h3>' +
        '<div class="hint" style="margin-bottom:6px">' + T('settings.notificationsHint') + '</div>' +
        '<div class="sound-events">' + notifHtml + '</div>' +
        '<label class="check" style="margin-top:10px"><input type="checkbox" id="s-desktop"' + (desktopOn ? ' checked' : '') + '> <span>' + T('settings.desktopNotify') + '</span></label>' +
        '<div class="hint">' + T('settings.desktopHint') + '</div>' +
        '<hr>' +
        '<label class="check"><input type="checkbox" id="s-push"> <span>' + T('settings.pushNotify') + '</span></label>' +
        '<div class="hint" id="s-push-hint">' + T('settings.pushHint') + '</div></div>';

      pAccount += '<div class="settings-block"><h3>' + T('settings.password') + '</h3>' +
        '<div class="field"><label>' + T('settings.oldPassword') + '</label><input class="input" type="password" id="p-old" autocomplete="current-password"></div>' +
        '<div class="field"><label>' + T('settings.newPassword') + '</label><input class="input" type="password" id="p-new" autocomplete="new-password"></div>' +
        '<button class="btn" id="change-pass">' + UI.icon('key') + ' ' + T('settings.changePassword') + '</button></div>';

      pAccount += '<div class="settings-block"><h3>' + T('settings.account') + '</h3>' +
        '<div class="tiny muted" style="margin-bottom:8px">@' + UI.esc(u.username) + ' · ' + T('profile.joined') + ' ' + UI.formatDate(u.created) + '</div>' +
        '<button class="btn btn-danger" id="logout-2">' + UI.icon('right-from-bracket') + ' ' + T('settings.logout') + '</button></div>';

      // ---- delete account: the one action that cannot be undone, so it gets its
      // own block, its own warning, and a password. Hiding it in a menu would be
      // the dark pattern; putting it next to "log out" would be the other one.
      if (state.site.allowAccountDelete !== false) {
        pAccount += '<div class="settings-block danger-zone"><h3>' + UI.icon('triangle-exclamation') + ' ' +
          T('settings.dangerZone') + '</h3>' +
          '<div class="tiny muted" style="margin-bottom:8px">' + T('settings.deleteAccountHint') + '</div>' +
          '<button class="btn btn-danger" id="delete-account">' + UI.icon('trash') + ' ' + T('settings.deleteAccount') + '</button>' +
          '</div>';
      }

      // ---- assembly: a tab strip, then one panel at a time
      var tabs = [
        { id: 'profile', icon: 'id-card', label: T('settings.tabProfile'), body: pProfile },
        { id: 'look', icon: 'palette', label: T('settings.tabLook'), body: pLook, stack: true },
        { id: 'notify', icon: 'bell', label: T('settings.tabNotify'), body: pNotify },
        { id: 'privacy', icon: 'lock', label: T('settings.tabPrivacy'), body: pPrivacy },
        { id: 'account', icon: 'user-gear', label: T('settings.tabAccount'), body: pAccount }
      ];
      // remember the last tab so a reload does not bounce back to the first one
      var activeTab = 'profile';
      try { activeTab = localStorage.getItem('social.settingsTab') || 'profile'; } catch (e) { }
      var known = false;
      for (var tb = 0; tb < tabs.length; tb++) if (tabs[tb].id === activeTab) known = true;
      if (!known) activeTab = 'profile';

      html += '<div class="settings-tabs" role="tablist">';
      for (var tt = 0; tt < tabs.length; tt++) {
        html += '<button type="button" class="settings-tab' + (tabs[tt].id === activeTab ? ' active' : '') +
          '" role="tab" aria-selected="' + (tabs[tt].id === activeTab ? 'true' : 'false') +
          '" data-settings-tab="' + tabs[tt].id + '">' + UI.icon(tabs[tt].icon) +
          ' <span>' + UI.esc(tabs[tt].label) + '</span></button>';
      }
      html += '</div>';

      for (var tp = 0; tp < tabs.length; tp++) {
        html += '<div class="settings-panel' + (tabs[tp].id === activeTab ? '' : ' hidden') +
          '" data-settings-panel="' + tabs[tp].id + '" role="tabpanel">' +
          '<div class="settings-grid' + (tabs[tp].stack ? ' stack' : '') + '">' + tabs[tp].body + '</div></div>';
      }

      html += '</div></div>';
      main.innerHTML = html;

      // tab switching: instant, remembered, and it never re-renders the form, so
      // a half-typed password survives a look at another panel
      var tabBtns = document.querySelectorAll('[data-settings-tab]');
      for (var tb2 = 0; tb2 < tabBtns.length; tb2++) {
        tabBtns[tb2].addEventListener('click', function () {
          var id = this.getAttribute('data-settings-tab');
          for (var a = 0; a < tabBtns.length; a++) {
            var on = tabBtns[a].getAttribute('data-settings-tab') === id;
            tabBtns[a].className = 'settings-tab' + (on ? ' active' : '');
            tabBtns[a].setAttribute('aria-selected', on ? 'true' : 'false');
          }
          var panels = document.querySelectorAll('[data-settings-panel]');
          for (var b = 0; b < panels.length; b++) {
            var show = panels[b].getAttribute('data-settings-panel') === id;
            panels[b].className = 'settings-panel' + (show ? '' : ' hidden');
          }
          try { localStorage.setItem('social.settingsTab', id); } catch (e) { }
          SoundFX.play('click');
        });
      }

      // avatar
      var ab = document.getElementById('avatar-btn');
      var af = document.getElementById('avatar-file');
      if (ab && af) {
        ab.addEventListener('click', function () { af.click(); });
        af.addEventListener('change', function () {
          var f = af.files && af.files[0];
          if (!f) return;
          UI.fileToDataUrl(f, (state.site.maxAvatarKB || 512) * 1024, function (e2, dataUrl) {
            if (e2) { UI.toast(e2 === 'too-large' ? T('settings.avatarHint', state.site.maxAvatarKB) : T('errors.generic'), 'err'); return; }
            Api.request('POST', '/api/avatar', { data: dataUrl }, function (e3, d3) {
              if (e3) { UI.toast(Api.errorText(e3), 'err'); return; }
              state.user.avatar = d3.avatar;
              UI.toast(T('settings.saved'), 'ok');
              SoundFX.play('success');
              App.route();
            });
          });
        });
      }

      // profile save
      function saveProfile(btn) {
        if (btn) btn.disabled = true;
        Api.request('POST', '/api/profile', {
          displayName: App.val('s-name'),
          status: App.val('s-status'),
          bio: App.val('s-bio'),
          city: App.val('s-city'),
          country: App.val('s-country'),
          birthday: App.val('s-birthday'),
          gender: App.val('s-gender'),
          website: App.val('s-website'),
          email: App.val('s-email'),
          favGames: App.val('s-favgames'),
          favMovies: App.val('s-favmovies'),
          favMusic: App.val('s-favmusic'),
          favBooks: App.val('s-favbooks'),
          mood: App.val('s-mood')
        }, function (e2, d2) {
          if (btn) btn.disabled = false;
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          state.user = d2.user;
          UI.toast(T('profile.saved'), 'ok');
          SoundFX.play('success');
          App.renderShell();
          App.route();
        });
      }
      var sp = document.getElementById('save-profile');
      if (sp) sp.addEventListener('click', function () { saveProfile(sp); });
      var sib = document.getElementById('save-interests');
      if (sib) sib.addEventListener('click', function () { saveProfile(sib); });

      // themes
      var tds = document.querySelectorAll('[data-theme-pick]');
      for (var ti = 0; ti < tds.length; ti++) {
        tds[ti].addEventListener('click', function () {
          var name = this.getAttribute('data-theme-pick');
          UI.applyTheme(name);
          SoundFX.play('theme');
          App.saveSetting({ theme: name });
          for (var z = 0; z < tds.length; z++) tds[z].className = 'theme-dot ' + tds[z].getAttribute('data-theme-pick');
          this.className += ' active';
        });
      }

      // templates: applied instantly, remembered per browser, and stored on the
      // account too so the choice follows the user to another device
      var sds = document.querySelectorAll('[data-skin-pick]');
      for (var si2 = 0; si2 < sds.length; si2++) {
        sds[si2].addEventListener('click', function () {
          if (this.disabled) return;
          var id = this.getAttribute('data-skin-pick');
          UI.applySkin(id);
          // a new template may carry its own atmosphere; the picker reflects that
          var fxSel = document.getElementById('s-effect');
          if (fxSel) fxSel.value = UI.getEffect();
          SoundFX.play('theme');
          App.saveSetting({ skin: id });
          for (var z2 = 0; z2 < sds.length; z2++) {
            sds[z2].className = 'skin-row';
            sds[z2].setAttribute('aria-selected', 'false');
          }
          this.className = 'skin-row active';
          this.setAttribute('aria-selected', 'true');
        });
      }

      // effects: independent of the template, so a user can keep a skin and
      // turn the atmosphere off (or put horror's VHS on top of anything)
      var fxSelect = document.getElementById('s-effect');
      if (fxSelect) fxSelect.addEventListener('change', function () {
        UI.applyEffect(fxSelect.value, true);
        App.saveSetting({ effect: fxSelect.value });
      });

      // font sets: applied instantly and remembered on the account
      var fds = document.querySelectorAll('[data-font-pick]');
      for (var fd = 0; fd < fds.length; fd++) {
        fds[fd].addEventListener('click', function () {
          var id = this.getAttribute('data-font-pick');
          UI.applyFont(id);
          SoundFX.play('click');
          App.saveSetting({ font: id });          for (var z = 0; z < fds.length; z++) {
            fds[z].className = 'font-row';
            fds[z].setAttribute('aria-selected', 'false');
          }
          this.className = 'font-row active';
          this.setAttribute('aria-selected', 'true');
        });
      }

      // sound packs: "theme" follows the template, the rest are standalone
      var packSelect = document.getElementById('s-pack');
      if (packSelect) packSelect.addEventListener('change', function () {
        SoundFX.setPack(packSelect.value);
        try { localStorage.setItem('social.pack', packSelect.value); } catch (e) { }
        App.saveSetting({ pack: packSelect.value });
        SoundFX.play('message');
      });
      var soundTest = document.getElementById('sound-test');
      if (soundTest) soundTest.addEventListener('click', function () {
        SoundFX.play('post');
      });

      // language
      var sl = document.getElementById('s-lang');
      if (sl) sl.addEventListener('change', function () {
        I18N.setLang(sl.value);
        App.saveSetting({ lang: sl.value });
        App.renderShell();
        App.route();
      });

      // sound
      var ss = document.getElementById('s-sound');
      if (ss) ss.addEventListener('change', function () {
        SoundFX.setEnabled(ss.checked);
        App.saveSetting({ sound: ss.checked });
      });
      var sv = document.getElementById('s-volume');
      if (sv) sv.addEventListener('input', function () { SoundFX.setVolume(sv.value); });
      var se = document.querySelectorAll('[data-sound-event]');
      for (var si = 0; si < se.length; si++) {
        se[si].addEventListener('change', function () {
          SoundFX.setEventEnabled(this.getAttribute('data-sound-event'), this.checked);
        });
      }

      // notification types: unchecked boxes are muted on the server
      var nts = document.querySelectorAll('[data-notify-type]');
      function saveNotifyPrefs() {
        var mute = [];
        for (var q = 0; q < nts.length; q++) {
          if (!nts[q].checked) mute.push(nts[q].getAttribute('data-notify-type'));
        }
        Api.request('POST', '/api/settings', { notifyMute: mute }, function (e2, d2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          if (d2 && d2.user) state.user = d2.user;
        });
      }
      for (var ni = 0; ni < nts.length; ni++) nts[ni].addEventListener('change', saveNotifyPrefs);

      var db = document.getElementById('s-desktop');
      if (db) db.addEventListener('change', function () {
        if (!db.checked) {
          try { localStorage.setItem('social.desktop', '0'); } catch (e) { }
          return;
        }
        if (!window.Notification) {
          db.checked = false;
          UI.toast(T('settings.desktopUnsupported'), 'err');
          return;
        }
        Notification.requestPermission(function (p) {
          if (p === 'granted') {
            try { localStorage.setItem('social.desktop', '1'); } catch (e) { }
            UI.toast(T('settings.desktopOn'), 'ok');
          } else {
            db.checked = false;
            UI.toast(T('settings.desktopDenied'), 'err');
          }
        });
      });

      // push: the only notification that arrives with the tab closed
      var pushBox = document.getElementById('s-push');
      var pushHint = document.getElementById('s-push-hint');
      if (pushBox && window.PushUI) {
        var setPushHint = function (state) {
          if (!pushHint) return;
          if (state === 'on') pushHint.textContent = T('settings.pushOn');
          else if (state === 'blocked') pushHint.textContent = T('settings.pushBlocked');
          else if (state === 'unsupported') pushHint.textContent = T('settings.pushUnsupported');
          else pushHint.textContent = T('settings.pushHint');
        };
        PushUI.state().then(function (state) {
          pushBox.checked = state === 'on';
          pushBox.disabled = state === 'unsupported' || state === 'blocked';
          setPushHint(state);
        });
        pushBox.addEventListener('change', function () {
          if (pushBox.checked) {
            pushBox.disabled = true;
            PushUI.enable().then(function () {
              pushBox.disabled = false;
              setPushHint('on');
              UI.toast(T('settings.pushOnToast'), 'ok');
            }).catch(function (e) {
              pushBox.disabled = false;
              pushBox.checked = false;
              setPushHint('off');
              UI.toast((e && e.message) || T('settings.pushDenied'), 'err');
            });
          } else {
            PushUI.disable().then(function () {
              setPushHint('off');
              UI.toast(T('settings.pushOffToast'), 'info');
            }).catch(function () { });
          }
        });
      }

      // privacy + hide online
      var pr = document.getElementById('s-privacy');
      if (pr) pr.addEventListener('change', function () { App.saveSetting({ privacy: pr.value }); });

      // per-area privacy: collect every switch and send them as one object
      var privacySelects = document.querySelectorAll('[data-privacy]');
      for (var pi = 0; pi < privacySelects.length; pi++) {
        privacySelects[pi].addEventListener('change', function () {
          var map = {};
          var all = document.querySelectorAll('[data-privacy]');
          for (var k = 0; k < all.length; k++) map[all[k].getAttribute('data-privacy')] = all[k].value;
          App.saveSetting({ privacyPrefs: map });
          UI.toast(T('common.saved'), 'ok');
        });
      }
      var sh = document.getElementById('s-hide');
      if (sh) sh.addEventListener('change', function () { App.saveSetting({ hideOnline: sh.checked }); });

      // password
      var cp = document.getElementById('change-pass');
      if (cp) cp.addEventListener('click', function () {
        var oldP = App.val('p-old');
        var newP = App.val('p-new');
        if (newP.length < 8) { UI.toast(T('auth.passwordShort'), 'err'); return; }
        cp.disabled = true;
        var iter = (Api.hs && Api.hs.kdfIterations) || 12000;
        var oldV = DptCrypto.deriveVerifier(oldP, state.user.username, iter);
        var newV = DptCrypto.deriveVerifier(newP, state.user.username, iter);
        Api.request('POST', '/api/password', { oldVerifier: oldV, newVerifier: newV }, function (e2) {
          cp.disabled = false;
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          Api.clearSession();
          state.authed = false;
          UI.toast(T('settings.passwordChanged'), 'ok');
          SoundFX.play('success');
          App.renderAuth('login');
        });
      });

      var lo = document.getElementById('logout-2');
      if (lo) lo.addEventListener('click', App.doLogout);

      var del = document.getElementById('delete-account');
      if (del) del.addEventListener('click', function () {
        // Two steps on purpose: a confirm, then the password. The server checks the
        // password itself - an open session must not be enough to erase an account.
        UI.confirm(T('settings.deleteAccount'), T('settings.deleteAccountConfirm'),
          T('common.continue'), function () {
            UI.prompt({
              title: T('settings.deleteAccount'),
              label: T('settings.deleteAccountPassword'),
              icon: 'key', maxlength: 200, ok: T('settings.deleteAccountFinal')
            }, function (pw) {
              if (pw === null) return;
              if (!pw) { UI.toast(T('auth.passwordShort'), 'err'); return; }
              var iter = (Api.hs && Api.hs.kdfIterations) || 12000;
              var verifier = DptCrypto.deriveVerifier(pw, state.user.username, iter);
              Api.request('POST', '/api/account/delete', { verifier: verifier }, function (err) {
                if (err) { UI.toast(Api.errorText(err), 'err'); return; }
                Api.clearSession();
                state.authed = false;
                UI.toast(T('settings.deleteAccountDone'), 'ok');
                App.renderAuth('login');
              });
            });
          }, true);
      });
    });
  };

  // ----------------------------------------------------------------- admin

  views.admin = function (main, r) {
    var site = state.site || {};
    if (!site.adminBoard) {
      var port = site.adminPort || 0;
      var host = location.hostname;
      var link = port ? (location.protocol + '//' + host + ':' + port + '/#/admin') : '';
      main.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('shield-halved') + ' ' + T('admin.title') + '</div>' +
        '<div class="card-b">' + UI.empty('lock', T('admin.title'),
          port ? (T('admin.onOtherPort') + ' ' + link) : T('admin.disabled')) +
        (link ? '<div class="center"><a class="btn btn-primary" href="' + UI.attr(link) + '">' + T('admin.open') + '</a></div>' : '') +
        '</div></div>';
      return;
    }
    var sub = r.parts[1] || 'overview';
    if (state.adminLogs.timer) { clearInterval(state.adminLogs.timer); state.adminLogs.timer = null; }
    // a janitor sees only the tabs their rights cover
    var tabs = '<div class="feed-tabs" style="margin-bottom:10px">' +
      adminTab('overview', 'chart-pie', T('admin.overview'), sub) +
      (hasPerm('users') ? adminTab('users', 'users', T('admin.users'), sub) : '') +
      (isAdminUser() ? adminTab('ai', 'robot', T('admin.ai'), sub) : '') +
      (hasPerm('reports') ? adminTab('reports', 'flag', T('admin.reports'), sub) : '') +
      (hasPerm('stickers') ? adminTab('stickers', 'icons', T('admin.stickersTab'), sub) : '') +
      (hasPerm('feedback') ? adminTab('feedback', 'comment-dots', T('admin.feedback'), sub) : '') +
      (isAdminUser() ? adminTab('storage', 'hard-drive', T('admin.storageTitle'), sub) : '') +
      (isAdminUser() ? adminTab('settings', 'sliders', T('admin.settings'), sub) : '') +
      (hasPerm('logs') ? adminTab('logs', 'terminal', T('admin.logs'), sub) : '') +
      '</div>';
    main.innerHTML = tabs + '<div id="admin-body">' + spinnerCard() + '</div>';
    var body = document.getElementById('admin-body');
    if (sub === 'users' && hasPerm('users')) adminUsers(body);
    else if (sub === 'ai' && isAdminUser()) adminAi(body);
    else if (sub === 'storage' && isAdminUser()) adminStorage(body);
    else if (sub === 'settings' && isAdminUser()) adminSettings(body);
    else if (sub === 'reports' && hasPerm('reports')) adminReports(body);
    else if (sub === 'stickers' && hasPerm('stickers')) adminStickers(body);
    else if (sub === 'feedback' && hasPerm('feedback')) adminFeedback(body);
    else if (sub === 'logs' && hasPerm('logs')) adminLogs(body);
    else adminOverview(body);
  };

  /// True when the signed-in account holds one granular right. The server also
  /// enforces this; here it only decides what to draw.
  function hasPerm(flag) {
    if (isAdminUser()) return true;
    var list = (state.me && state.me.perms) || [];
    for (var i = 0; i < list.length; i++) if (list[i] === flag) return true;
    return false;
  }

  function isAdminUser() {
    return !!(state.me && state.me.isAdmin) || (state.user && state.user.role === 'admin');
  }

  function adminTab(key, iconName, label, active) {
    return '<a class="tab2' + (active === key ? ' active' : '') + '" href="#/admin/' + key + '">' + UI.icon(iconName) + ' ' + UI.esc(label) + '</a>';
  }

  function adminOverview(body) {
    Api.request('GET', '/api/admin/overview', null, function (err, data) {
      if (err) { body.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var c = data.counts || {};
      var html = '<div class="admin-grid">' +
        stat('users', c.users, T('admin.users')) +
        stat('online', c.online, T('admin.online')) +
        stat('posts', c.posts, T('admin.posts')) +
        stat('comments', c.comments, T('admin.comments')) +
        stat('messages', c.messages, T('admin.messages')) +
        stat('groups', c.groups, T('admin.groups')) +
        stat('sessions', c.sessions, T('admin.sessions')) +
        stat('reports', c.openReports, T('admin.openReports'), c.openReports ? 'warn' : 'ok') +
        '</div>';
      html += '<div class="card"><div class="card-h">' + UI.icon('screwdriver-wrench') + ' ' + T('admin.tools') +
        '<span class="right"><button class="btn btn-xs" id="adm-backup">' + T('admin.backup') + '</button> <button class="btn btn-xs" id="adm-reload">' + T('admin.reload') + '</button> <button class="btn btn-xs" id="adm-repair">' + T('admin.repair') + '</button> <button class="btn btn-xs btn-primary" id="adm-broadcast">' + T('admin.broadcast') + '</button></span></div>' +
        '<div class="card-b"><div class="info-table" style="font-size:12px">' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.storage') + '</span><b>' +
        (isAdminUser() ? '<a href="#/admin/storage">' + UI.bytes(data.storageBytes) + ' ' + UI.icon('arrow-right') + '</a>' : UI.bytes(data.storageBytes)) + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.lastSave') + '</span><b>' + UI.timeAgo(data.lastSave) + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.uptime') + '</span><b>' + Math.floor((data.uptimeSec || 0) / 60) + 'm</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.peak') + '</span><b>' + data.peakOnline + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.apiRequests') + '</span><b>' + data.apiRequests + ' / ' + data.apiErrors + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.activeWaits') + '</span><b>' + (data.activeWaits || 0) + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.threadsFree') + '</span><b>' + (data.threadsFree || 0) + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:4px 0"><span class="muted">' + T('admin.memory') + '</span><b>' + (data.memoryMB || 0) + ' MB</b></div>' +
        (data.storageReadOnly ? '<div class="alert err" style="margin-top:8px">' + T('admin.readOnly') + ': ' + UI.esc(data.saveError || '') + '</div>' : '') +
        '</div></div></div>';
      html += '<div class="card"><div class="card-h">' + UI.icon('user-plus') + ' ' + T('admin.recentUsers') + '</div><div class="card-b flush"><div class="table-wrap"><table class="table"><thead><tr><th>#</th><th>' + T('auth.username') + '</th><th>' + T('admin.role') + '</th><th>' + T('profile.joined') + '</th><th></th></tr></thead><tbody>';
      var ru = data.recentUsers || [];
      for (var i = 0; i < ru.length; i++) {
        var u = ru[i];
        html += '<tr><td>' + u.id + '</td><td><div class="user-cell">' + UI.avatar(u, 22) + '<a href="#/u/' + encodeURIComponent(u.username) + '">' + UI.esc(u.displayName) + '</a></div></td>' +
          '<td>' + UI.esc(u.role) + '</td><td>' + UI.formatDate(u.created) + '</td>' +
          '<td><a class="btn btn-xs" href="#/admin/users">' + T('common.open') + '</a></td></tr>';
      }
      html += '</tbody></table></div></div></div>';
      html += '<div class="card"><div class="card-h">' + UI.icon('flag') + ' ' + T('admin.reports') + '</div><div class="card-b flush">' + reportsHtml(data.reports || []) + '</div></div>';
      html += '<div class="card"><div class="card-h">' + UI.icon('terminal') + ' ' + T('admin.logs') + '</div><div class="card-b">' + logHtml(data.logs || []) + '</div></div>';
      body.innerHTML = html;
      bindAdminTools(body);
      bindReportActions(body);
    });
  }

  function stat(iconName, value, label, cls) {
    return '<div class="admin-stat ' + (cls || '') + '"><b>' + (value === undefined ? 0 : value) + '</b><span>' + UI.esc(label) + '</span></div>';
  }

  function bindAdminTools(scope) {
    var b = scope.querySelector('#adm-backup');
    if (b) b.addEventListener('click', function () {
      Api.request('POST', '/api/admin/backup', {}, function (err, data) {
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        UI.toast(T('admin.backupDone') + ': ' + data.path, 'ok');
      });
    });
    var r = scope.querySelector('#adm-reload');
    if (r) r.addEventListener('click', function () {
      Api.request('POST', '/api/admin/reload', {}, function (err, data) {
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        UI.toast(T('admin.reloaded'), 'ok');
      });
    });
    var p = scope.querySelector('#adm-repair');
    if (p) p.addEventListener('click', function () {
      Api.request('POST', '/api/admin/repair', {}, function (err) {
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        UI.toast(T('admin.repaired'), 'ok');
        App.route();
      });
    });
    var bc = scope.querySelector('#adm-broadcast');
    if (bc) bc.addEventListener('click', function () {
      UI.modal({
        title: T('admin.broadcast'),
        icon: 'bullhorn',
        body: '<div class="field"><label>' + T('admin.broadcastText') + '</label><textarea class="textarea" id="bc-text" maxlength="500"></textarea></div>',
        actions: [
          { label: T('common.cancel'), cls: 'btn-ghost' },
          {
            label: T('admin.send'), cls: 'btn-primary', onClick: function (box) {
              var text = box.querySelector('#bc-text').value.trim();
              if (!text) return false;
              Api.request('POST', '/api/admin/broadcast', { text: text }, function (err, data) {
                if (err) { UI.toast(Api.errorText(err), 'err'); return; }
                UI.toast(T('admin.delivered', data.delivered), 'ok');
                SoundFX.play('success');
              });
            }
          }
        ]
      });
    });
  }

  function adminUsers(body) {
    var q = App.qs('q') || '';
    var filter = App.qs('filter') || '';
    var filters = [['', T('admin.filterAll')], ['online', T('admin.online')],
      ['staff', T('admin.filterStaff')], ['banned', T('admin.filterBanned')],
      ['deleted', T('admin.filterDeleted')]];
    var chips = '';
    for (var f = 0; f < filters.length; f++) {
      chips += '<a class="chip' + (filters[f][0] === filter ? ' active' : '') + '" href="#/admin/users' +
        userListQuery(q, filters[f][0]) + '">' + UI.esc(filters[f][1]) + '</a>';
    }
    body.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('users') + ' ' + T('admin.users') +
      '<span class="right"><button class="btn btn-xs" id="adm-badges-recalc">' + UI.icon('trophy') + ' ' + T('admin.badgesRecalc') + '</button></span></div><div class="card-b">' +
      '<form id="adm-user-search" style="display:flex;gap:7px;margin-bottom:8px">' +
      '<input class="input" id="adm-q" type="search" value="' + UI.attr(q) + '" placeholder="' + UI.attr(T('people.search')) + '">' +
      '<button class="btn btn-primary" type="submit">' + T('common.search') + '</button></form>' +
      '<div class="chips" style="margin-bottom:10px">' + chips + '</div>' +
      '<div id="adm-users-list">' + UI.spinner() + '</div></div></div>';
    document.getElementById('adm-user-search').addEventListener('submit', function (e) {
      e.preventDefault();
      var v = document.getElementById('adm-q').value.trim();
      App.go('#/admin/users' + userListQuery(v, filter));
    });
    var recalc = document.getElementById('adm-badges-recalc');
    if (recalc) recalc.addEventListener('click', function () {
      recalc.disabled = true;
      Api.request('POST', '/api/admin/badges/recalc', {}, function (err, data) {
        recalc.disabled = false;
        if (err) { UI.toast(Api.errorText(err), 'err'); return; }
        UI.toast(T('admin.badgesRecalcDone', (data && data.granted) || 0), 'ok');
        SoundFX.play('success');
      });
    });
    loadAdminUsers(q, filter, 0, false);
  }

  /// Builds the users-list query string, skipping whatever is empty so the URL
  /// stays readable and shareable.
  function userListQuery(q, filter) {
    var parts = [];
    if (q) parts.push('q=' + encodeURIComponent(q));
    if (filter) parts.push('filter=' + encodeURIComponent(filter));
    return parts.length ? '?' + parts.join('&') : '';
  }

  function loadAdminUsers(q, filter, offset, append) {
    var box = document.getElementById('adm-users-list');
    Api.request('GET', '/api/admin/users?limit=40&offset=' + offset +
      (q ? '&q=' + encodeURIComponent(q) : '') +
      (filter ? '&filter=' + encodeURIComponent(filter) : ''), null, function (err, data) {
      if (err) { box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var users = data.users || [];
      if (!users.length) {
        if (!append) box.innerHTML = '<div class="empty" style="padding:24px 8px"><div class="empty-icon">' +
          UI.icon('users') + '</div><div>' + T('admin.noUsers') + '</div></div>';
        return;
      }
      // a count above the table, so a filter cannot silently look like an empty site
      var head = '<div class="tiny muted" style="margin-bottom:6px">' +
        T('admin.showingCount', Math.min(offset + users.length, data.total), data.total) + '</div>';
      var html = '<div class="table-wrap"><table class="table"><thead><tr><th>#</th><th>' + T('auth.username') + '</th><th>' + T('admin.role') + '</th><th>' + T('profile.posts') + '</th><th>' + T('profile.friends') + '</th><th>' + T('profile.joined') + '</th><th></th></tr></thead><tbody>';
      for (var i = 0; i < users.length; i++) {
        var u = users[i];
        html += '<tr><td>' + u.id + '</td><td><div class="user-cell">' + UI.avatar(u, 22) +
          '<a href="#/u/' + encodeURIComponent(u.username) + '">' + UI.esc(u.displayName) + '</a>' +
          (u.banned ? ' <span class="badge err">' + UI.icon('ban') + '</span>' : '') +
          (u.deleted ? ' <span class="badge">deleted</span>' : '') + '</div></td>' +
          '<td>' + UI.esc(u.role) + '</td><td>' + u.posts + '</td><td>' + u.friends + '</td><td>' + UI.formatDate(u.created) + '</td>' +
          '<td><div class="actions"><button class="btn btn-xs adm-user" data-id="' + u.id + '">' + T('common.edit') + '</button></div></td></tr>';
      }
      html += '</tbody></table></div>';
      if (data.hasMore) html += '<button class="load-more" id="adm-users-more" style="margin-top:8px">' + T('people.loadMore') + '</button>';
      if (append) box.insertAdjacentHTML('beforeend', html);
      else box.innerHTML = head + html;
      var btns = box.querySelectorAll('.adm-user');
      for (var j = 0; j < btns.length; j++) {
        btns[j].addEventListener('click', function () { adminUserModal(this.getAttribute('data-id')); });
      }
      var more = document.getElementById('adm-users-more');
      if (more) more.addEventListener('click', function () {
        more.parentNode.removeChild(more);
        loadAdminUsers(q, filter, offset + users.length, true);
      });
    });
  }

  /// <summary>
  /// Storage audit. Deliberately read-only: it says how big each folder is, what
  /// the biggest files are, which files nothing references and which records point
  /// at files that are gone. Deleting is a decision, so the panel links the files
  /// and leaves the decision to the operator.
  /// </summary>
  function adminStorage(body) {
    body.innerHTML = spinnerCard();
    Api.request('GET', '/api/admin/storage?limit=25', null, function (err, data) {
      if (err) { body.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var total = data.totalBytes || 1;

      var html = '<div class="admin-grid">' +
        stat('hard-drive', UI.bytes(data.totalBytes), T('admin.mediaTotal')) +
        stat('file', data.totalFiles, T('admin.mediaFiles')) +
        stat('database', UI.bytes(data.jsonBytes), T('admin.jsonTotal')) +
        stat('broom', UI.bytes(data.orphanBytes), T('admin.orphanBytes'),
          data.orphanCount ? 'warn' : 'ok') +
        '</div>';

      // folders
      html += '<div class="card"><div class="card-h">' + UI.icon('folder-tree') + ' ' + T('admin.folders') + '</div><div class="card-b">';
      var folders = data.folders || [];
      if (!folders.length) html += '<div class="tiny muted">' + T('admin.nothingYet') + '</div>';
      else {
        html += '<div class="store-bars">';
        for (var i = 0; i < folders.length; i++) {
          var pct = Math.max(1, Math.round(folders[i].bytes * 100 / total));
          html += '<div class="store-bar-row">' +
            '<span class="store-bar-name">' + UI.esc(folders[i].name) + '</span>' +
            '<span class="store-bar-track"><span class="store-bar-fill" style="width:' + pct + '%"></span></span>' +
            '<span class="store-bar-val">' + UI.bytes(folders[i].bytes) + '</span></div>';
        }
        html += '</div>';
      }
      html += '</div></div>';

      // biggest files
      html += '<div class="card"><div class="card-h">' + UI.icon('arrow-up-wide-short') + ' ' + T('admin.biggest') + '</div><div class="card-b">';
      var big = data.biggest || [];
      if (!big.length) html += '<div class="tiny muted">' + T('admin.nothingYet') + '</div>';
      else {
        html += '<div class="table-wrap"><table class="table"><thead><tr><th>' + T('admin.path') + '</th><th>' +
          T('admin.size') + '</th><th>' + T('admin.modified') + '</th></tr></thead><tbody>';
        for (var b = 0; b < big.length; b++) {
          html += '<tr><td><a href="/media/' + UI.attr(big[b].path) + '" target="_blank" rel="noopener noreferrer">' +
            UI.esc(big[b].path) + '</a></td><td>' + UI.bytes(big[b].bytes) + '</td><td class="tiny muted">' +
            UI.formatDate(big[b].modified) + '</td></tr>';
        }
        html += '</tbody></table></div>';
      }
      html += '</div></div>';

      // orphans
      var orphans = data.orphans || [];
      var cleanupDays = data.cleanupDays === undefined ? 7 : data.cleanupDays;
      html += '<div class="card"><div class="card-h">' + UI.icon('broom') + ' ' + T('admin.orphans') +
        '<span class="right tiny muted">' + data.orphanCount + ' · ' + UI.bytes(data.orphanBytes) + '</span></div><div class="card-b">' +
        '<div class="tiny muted" style="margin-bottom:8px">' + T('admin.orphansHint') + '</div>';
      if (!orphans.length) html += '<div class="tiny muted">' + T('admin.noOrphans') + '</div>';
      else {
        html += '<div class="table-wrap"><table class="table"><thead><tr><th>' + T('admin.path') + '</th><th>' +
          T('admin.size') + '</th><th>' + T('admin.modified') + '</th></tr></thead><tbody>';
        for (var o = 0; o < orphans.length; o++) {
          html += '<tr><td><a href="/media/' + UI.attr(orphans[o].path) + '" target="_blank" rel="noopener noreferrer">' +
            UI.esc(orphans[o].path) + '</a></td><td>' + UI.bytes(orphans[o].bytes) + '</td><td class="tiny muted">' +
            UI.formatDate(orphans[o].modified) + '</td></tr>';
        }
        html += '</tbody></table></div>';
      }

      // cleanup: preview first, delete second. The delete button is born disabled
      // and only a preview can wake it, because a one-click broom on a live server
      // is how a photograph nobody backed up disappears for good.
      html += '<hr>' +
        '<div style="margin:10px 0 4px"><b>' + UI.icon('broom') + ' ' + T('admin.orphanCleanup') + '</b></div>' +
        '<div class="tiny muted" style="margin-bottom:8px">' + T('admin.orphanCleanupHint') + '</div>' +
        '<div class="inline-fields">' +
        '<div class="field" style="margin-bottom:0"><label>' + T('admin.orphanOlderThan') + '</label>' +
        '<input class="input" id="store-days" type="number" min="0" max="3650" value="' + cleanupDays + '"></div>' +
        '<div class="field" style="margin-bottom:0;display:flex;align-items:flex-end;gap:6px">' +
        '<button class="btn" id="store-preview">' + UI.icon('magnifying-glass') + ' ' + T('admin.orphanPreview') + '</button>' +
        '<button class="btn btn-danger" id="store-delete" disabled>' + UI.icon('trash') + ' ' + T('admin.orphanDelete') + '</button>' +
        '</div></div>' +
        '<div id="store-preview-box" style="margin-top:8px"></div>';
      html += '</div></div>';

      // broken references
      var missing = data.missing || [];
      html += '<div class="card"><div class="card-h">' + UI.icon('link-slash') + ' ' + T('admin.missingFiles') +
        '<span class="right tiny muted">' + data.missingCount + '</span></div><div class="card-b">';
      if (!missing.length) html += '<div class="tiny muted">' + T('admin.noMissing') + '</div>';
      else {
        html += '<div class="table-wrap"><table class="table"><thead><tr><th>' + T('admin.path') + '</th><th>' +
          T('admin.referencedBy') + '</th></tr></thead><tbody>';
        for (var m = 0; m < missing.length; m++) {
          html += '<tr><td>' + UI.esc(missing[m].path) + '</td><td class="tiny muted">' +
            UI.esc(missing[m].where) + '</td></tr>';
        }
        html += '</tbody></table></div>';
      }
      html += '</div></div>';

      body.innerHTML = '<div style="display:flex;justify-content:flex-end;margin-bottom:8px">' +
        '<button class="btn btn-xs" id="adm-storage-refresh">' + UI.icon('rotate') + ' ' + T('admin.rescan') + '</button></div>' + html;
      var refresh = document.getElementById('adm-storage-refresh');
      if (refresh) refresh.addEventListener('click', function () { adminStorage(body); });

      // the cleanup form. `previewed` is the only thing that arms the delete
      // button, and it holds the days the preview actually ran with: changing the
      // number afterwards disarms it again, so the button can never delete with a
      // threshold nobody looked at.
      var daysInput = document.getElementById('store-days');
      var previewBtn = document.getElementById('store-preview');
      var deleteBtn = document.getElementById('store-delete');
      var previewBox = document.getElementById('store-preview-box');
      var previewed = -1;

      function disarm() {
        previewed = -1;
        deleteBtn.disabled = true;
        deleteBtn.innerHTML = UI.icon('trash') + ' ' + T('admin.orphanDelete');
      }

      daysInput.addEventListener('input', function () {
        if (previewed >= 0) {
          disarm();
          previewBox.innerHTML = '<div class="tiny muted">' + T('admin.orphanPreviewStale') + '</div>';
        }
      });

      previewBtn.addEventListener('click', function () {
        var days = Math.max(0, Math.min(3650, Number(daysInput.value) || 0));
        daysInput.value = days;
        previewBtn.disabled = true;
        previewBox.innerHTML = '<div class="center" style="padding:10px">' + UI.spinner() + '</div>';
        Api.request('POST', '/api/admin/storage/orphans/preview', { olderThanDays: days }, function (e, d) {
          previewBtn.disabled = false;
          if (e) {
            disarm();
            previewBox.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(e)) + '</div>';
            return;
          }
          if (!d.count) {
            disarm();
            previewBox.innerHTML = '<div class="tiny muted">' +
              UI.esc(T('admin.orphanNone', days)) + '</div>';
            return;
          }
          var list = d.files || [];
          var out = '<div class="tiny" style="margin-bottom:6px">' +
            UI.esc(T('admin.orphanWouldGo', d.count, UI.bytes(d.bytes))) + '</div>';
          out += '<div class="table-wrap"><table class="table"><thead><tr><th>' + T('admin.path') + '</th><th>' +
            T('admin.size') + '</th><th>' + T('admin.modified') + '</th></tr></thead><tbody>';
          for (var i = 0; i < list.length; i++) {
            out += '<tr><td>' + UI.esc(list[i].path) + '</td><td>' + UI.bytes(list[i].bytes) +
              '</td><td class="tiny muted">' + UI.formatDate(list[i].modified) + '</td></tr>';
          }
          out += '</tbody></table></div>';
          if (d.count > list.length)
            out += '<div class="tiny muted" style="margin-top:6px">' +
              UI.esc(T('admin.orphanListed', list.length, d.count)) + '</div>';
          if (d.capped)
            out += '<div class="alert warn" style="margin-top:6px">' +
              UI.esc(T('admin.orphanCapped', d.limit, d.count)) + '</div>';
          previewBox.innerHTML = out;
          previewed = days;
          deleteBtn.disabled = false;
          deleteBtn.innerHTML = UI.icon('trash') + ' ' + T('admin.orphanDeleteN', d.count, UI.bytes(d.bytes));
        });
      });

      deleteBtn.addEventListener('click', function () {
        if (previewed < 0) return;
        deleteBtn.disabled = true;
        previewBtn.disabled = true;
        Api.request('POST', '/api/admin/storage/orphans/delete', { olderThanDays: previewed }, function (e, d) {
          previewBtn.disabled = false;
          if (e) {
            previewBox.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(e)) + '</div>';
            disarm();
            return;
          }
          var msg = d.deleted
            ? T('admin.orphanDeleted', d.deleted, UI.bytes(d.bytes))
            : T('admin.orphanDeletedNone');
          if (d.remaining > 0) msg += ' ' + T('admin.orphanMoreLeft', d.remaining);
          UI.toast(msg, d.deleted ? 'ok' : 'info');
          SoundFX.play(d.deleted ? 'success' : 'click');
          // a rescan is the honest thing to show: the numbers on this page are
          // now out of date by exactly what was just removed
          adminStorage(body);
        });
      });
    });
  }

  function adminUserModal(id) {
    Api.request('GET', '/api/admin/user?id=' + encodeURIComponent(id), null, function (err, data) {
      if (err) { UI.toast(Api.errorText(err), 'err'); return; }
      var u = data.user || {};
      var canAdmin = data.canAdmin !== false;
      var personas = ['', 'friendly', 'troll', 'philosopher', 'gamer', 'musician', 'coder', 'doomer', 'hype'];

      var personaOpts = '';
      for (var i = 0; i < personas.length; i++) {
        var p = personas[i];
        personaOpts += '<option value="' + p + '"' + (u.persona === p ? ' selected' : '') + '>' +
          (p ? UI.esc(p) : T('admin.aiNone')) + '</option>';
      }
      var moodOpts = '';
      var moods = [['', T('admin.aiMoodNone')], ['happy', T('admin.aiHappy')], ['sad', T('admin.aiSad')], ['neutral', T('admin.aiNeutral')]];
      for (var m = 0; m < moods.length; m++) {
        moodOpts += '<option value="' + moods[m][0] + '"' + (u.mood === moods[m][0] ? ' selected' : '') + '>' + UI.esc(moods[m][1]) + '</option>';
      }

      var body = '';
      body += '<div style="display:flex;gap:10px;align-items:center;margin-bottom:12px">' +
        UI.avatar(u, 48) +
        '<div style="min-width:0"><div style="font-weight:700">' + UI.esc(u.displayName) + ' ' + UI.roleBadge(u.role) + '</div>' +
        '<div class="tiny muted">@' + UI.esc(u.username) + ' · #' + u.id + '</div>' +
        '<div class="tiny muted">' + T('admin.aiPosts') + ' ' + u.posts + ' · ' + T('profile.friends') + ' ' + u.friends +
        ' · ' + T('admin.sessions') + ' ' + (data.sessions || 0) + '</div></div></div>';

      if (u.banned) {
        body += '<div class="alert err">' + UI.icon('ban') + ' ' + UI.esc(u.banReason || T('admin.ban')) +
          (u.bannedUntil ? ' · ' + T('admin.until') + ' ' + UI.formatDate(u.bannedUntil, true) : '') + '</div>';
      }

      body += '<div class="field"><label>' + T('auth.displayName') + '</label><input class="input" id="au-name" maxlength="40" value="' + UI.attr(u.displayName) + '"></div>';
      body += '<div class="field"><label>' + T('settings.status') + '</label><input class="input" id="au-status" maxlength="140" value="' + UI.attr(u.status) + '"></div>';
      body += '<div class="field"><label>' + T('settings.email') + '</label><input class="input" id="au-email" value="' + UI.attr(u.email) + '"></div>';
      body += '<div class="inline-fields"><div class="field"><label>' + T('admin.aiPersona') + '</label><select class="select" id="au-persona">' + personaOpts + '</select></div>' +
        '<div class="field"><label>' + T('admin.aiMood') + '</label><select class="select" id="au-mood">' + moodOpts + '</select></div></div>';
      body += '<button class="btn btn-primary btn-sm" id="au-save">' + UI.icon('floppy-disk') + ' ' + T('common.save') + '</button>';

      if (canAdmin) {
        body += '<hr>';
        body += '<div class="field"><label>' + T('admin.role') + '</label><select class="select" id="au-role">' +
          '<option value="user"' + (u.role === 'user' ? ' selected' : '') + '>user</option>' +
          '<option value="moderator"' + (u.role === 'moderator' ? ' selected' : '') + '>moderator</option>' +
          '<option value="admin"' + (u.role === 'admin' ? ' selected' : '') + '>admin</option></select></div>';

        // quick role buttons; the policy decides which of them are legal
        var roleLocked = data.allowRoleChange === false;
        var selfBlocked = data.isSelf && data.allowSelfDemote === false;
        var lastBlocked = data.protectLastAdmin !== false && data.admins <= 1;
        var canGrantAdmin = !roleLocked && u.role !== 'admin';
        var canRevokeAdmin = !roleLocked && u.role === 'admin' && !selfBlocked && !lastBlocked;
        var canGrantMod = !roleLocked && u.role === 'user';
        var canRevokeMod = !roleLocked && u.role === 'moderator';

        body += '<div style="display:flex;gap:6px;flex-wrap:wrap;margin-bottom:10px">' +
          '<button class="btn btn-sm' + (canGrantAdmin ? ' btn-primary' : '') + '" id="au-grant-admin"' +
            (canGrantAdmin ? '' : ' disabled') + '>' + UI.icon('user-shield') + ' ' + T('admin.makeAdmin') + '</button>' +
          '<button class="btn btn-sm' + (canRevokeAdmin ? ' btn-danger' : '') + '" id="au-revoke-admin"' +
            (canRevokeAdmin ? '' : ' disabled') + '>' + UI.icon('user-slash') + ' ' + T('admin.revokeAdmin') + '</button>' +
          '<button class="btn btn-sm" id="au-grant-mod"' + (canGrantMod ? '' : ' disabled') + '>' + UI.icon('gavel') + ' ' + T('admin.makeMod') + '</button>' +
          '<button class="btn btn-sm" id="au-revoke-mod"' + (canRevokeMod ? '' : ' disabled') + '>' + UI.icon('gavel') + ' ' + T('admin.revokeMod') + '</button>' +
          '<button class="btn btn-sm' + (u.canGames ? '' : ' btn-ok') + '" id="au-games">' + UI.icon('gamepad') + ' ' +
            (u.canGames ? T('admin.forbidGames') : T('admin.allowGames')) + '</button>' +
          '<button class="btn btn-sm' + (u.vip ? '' : ' btn-ok') + '" id="au-vip">' + UI.icon('crown') + ' ' +
            (u.vip ? T('admin.removeVip') : T('admin.makeVip')) + '</button>' +
          '</div>';
        if (roleLocked) body += '<div class="hint">' + T('admin.roleLocked') + '</div>';
        else if (selfBlocked) body += '<div class="hint">' + T('admin.selfDemoteBlocked') + '</div>';
        else if (lastBlocked && u.role === 'admin') body += '<div class="hint">' + T('admin.lastAdminBlocked') + '</div>';

        body += '<div class="inline-fields"><div class="field"><label>' + T('admin.banReason') + '</label><input class="input" id="au-reason"></div>' +
          '<div class="field"><label>' + T('admin.days') + '</label><input class="input" id="au-days" type="number" min="0" value="7"></div></div>';
        body += '<div style="display:flex;gap:6px;flex-wrap:wrap">' +
          '<button class="btn btn-sm" id="au-role-btn"' + (selfBlocked ? ' disabled' : '') + '>' + UI.icon('user-shield') + ' ' + T('admin.setRole') + '</button>' +
          '<button class="btn btn-sm" id="au-warn">' + UI.icon('triangle-exclamation') + ' ' + T('admin.warn') + '</button>' +
          '<button class="btn btn-sm" id="au-reset">' + UI.icon('key') + ' ' + T('admin.reset') + '</button>' +
          (u.banned
            ? '<button class="btn btn-ok btn-sm" id="au-unban">' + UI.icon('unlock') + ' ' + T('admin.unban') + '</button>'
            : '<button class="btn btn-danger btn-sm" id="au-ban">' + UI.icon('ban') + ' ' + T('admin.ban') + '</button>') +
          '</div>';

        // chat mute: its own little row, because it has its own duration
        var mutedNow = !!u.mutedUntil;
        body += '<div class="inline-fields" style="margin-top:8px">' +
          '<div class="field"><label>' + T('admin.muteHours') + '</label>' +
          '<input class="input" id="au-mute-hours" type="number" min="0" max="720" value="' + (mutedNow ? 0 : 24) + '"></div>' +
          '<div class="field"><label>&nbsp;</label>' +
          '<button class="btn btn-sm' + (mutedNow ? ' btn-ok' : '') + '" id="au-mute">' + UI.icon('volume-xmark') + ' ' +
          (mutedNow ? T('admin.unmute') : T('admin.mute')) + '</button></div></div>';
        if (mutedNow) {
          body += '<div class="hint">' + UI.icon('volume-xmark') + ' ' + T('admin.mutedUntil') + ' ' +
            UI.formatDate(u.mutedUntil, true) + (u.muteReason ? ' · ' + UI.esc(u.muteReason) : '') + '</div>';
        }

        // granular moderator rights ("janitors"): empty = the old full set
        if (u.role === 'moderator') {
          var flags = ['posts', 'reports', 'warn', 'mute', 'feedback', 'users', 'logs', 'games', 'stickers'];
          var mine = {};
          var plist = u.perms || [];
          for (var pf = 0; pf < plist.length; pf++) mine[plist[pf]] = true;
          body += '<hr><div class="field"><label>' + UI.icon('user-shield') + ' ' + T('admin.perms') + '</label><div class="badge-picker">';
          for (var ff = 0; ff < flags.length; ff++) {
            body += '<label class="check"><input type="checkbox" class="au-perm" value="' + flags[ff] + '"' +
              (mine[flags[ff]] ? ' checked' : '') + '> <span>' + T('perm.' + flags[ff]) + '</span></label>';
          }
          body += '</div><div class="hint">' + T('admin.permsHint') + '</div>' +
            '<button class="btn btn-sm btn-primary" id="au-perms-save" style="margin-top:6px">' +
            UI.icon('floppy-disk') + ' ' + T('admin.permsSave') + '</button></div>';
        } else if (u.role === 'admin') {
          body += '<div class="hint" style="margin-top:8px">' + UI.icon('user-shield') + ' ' + T('admin.permsAdmin') + '</div>';
        }

        body += '<hr>';
        body += '<div style="display:flex;gap:6px;flex-wrap:wrap">' +
          '<button class="btn btn-danger btn-sm" id="au-purge">' + UI.icon('trash') + ' ' + T('admin.deleteForever') + '</button>' +
          '</div><div class="hint">' + T('admin.deleteForeverHint') + '</div>';

        // achievements: auto ones are granted by the server, manual ones only here
        var cat = (state.site && state.site.badges) || [];
        if (cat.length) {
          var owned = {};
          var parts = String(u.badges || '').split(',');
          for (var pi = 0; pi < parts.length; pi++) {
            var pid = parts[pi].replace(/^\s+|\s+$/g, '');
            if (pid) owned[pid] = true;
          }
          body += '<hr><div class="field"><label>' + UI.icon('trophy') + ' ' + T('admin.badges') + '</label><div class="badge-picker">';
          for (var bi = 0; bi < cat.length; bi++) {
            body += '<label class="check"><input type="checkbox" class="au-badge" value="' + UI.attr(cat[bi].id) + '"' +
              (owned[cat[bi].id] ? ' checked' : '') + '> <span>' + UI.icon(cat[bi].icon) + ' ' +
              UI.esc(T('badge.' + cat[bi].id)) +
              (cat[bi].manual ? ' <em class="tiny muted">' + T('admin.badgeManual') + '</em>' : '') +
              '</span></label>';
          }
          body += '</div></div>';
        }
      }

      var close = UI.modal({
        title: T('admin.editUser'),
        icon: 'user-pen',
        wide: true,
        body: body,
        actions: [{ label: T('common.close'), cls: 'btn-ghost' }]
      });

      var box = document.querySelector('.modal');
      if (!box) return;

      function send(action, extra, done) {
        var payload = { id: Number(u.id), action: action };
        if (extra) for (var k in extra) if (extra.hasOwnProperty(k)) payload[k] = extra[k];
        Api.request('POST', '/api/admin/user', payload, function (e2, d2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          if (done) { done(d2); return; }
          UI.toast(T('admin.saved'), 'ok');
          SoundFX.play('success');
          if (close) close();
          App.route();
        });
      }

      box.querySelector('#au-save').addEventListener('click', function () {
        send('edit', {
          displayName: App.val('au-name'),
          status: App.val('au-status'),
          email: App.val('au-email'),
          persona: App.val('au-persona'),
          mood: App.val('au-mood')
        });
      });

      if (!canAdmin) return;

      var roleBtn = box.querySelector('#au-role-btn');
      if (roleBtn) roleBtn.addEventListener('click', function () {
        send('role', { role: App.val('au-role') });
      });

      var ga = box.querySelector('#au-grant-admin');
      if (ga) ga.addEventListener('click', function () { send('grant-admin'); });

      var ra = box.querySelector('#au-revoke-admin');
      if (ra) ra.addEventListener('click', function () {
        UI.confirm(T('admin.revokeAdmin'), T('admin.confirmRevokeAdmin'), T('admin.revokeAdmin'), function () {
          send('revoke-admin');
        }, true);
      });

      var gm = box.querySelector('#au-grant-mod');
      if (gm) gm.addEventListener('click', function () { send('grant-mod'); });

      var rm = box.querySelector('#au-revoke-mod');
      if (rm) rm.addEventListener('click', function () { send('role', { role: 'user' }); });

      var gmBtn = box.querySelector('#au-games');
      if (gmBtn) gmBtn.addEventListener('click', function () {
        send('allow-games', { on: !u.canGames });
      });

      var vipBtn = box.querySelector('#au-vip');
      if (vipBtn) vipBtn.addEventListener('click', function () {
        send('vip', { on: !u.vip });
      });

      var warn = box.querySelector('#au-warn');
      if (warn) warn.addEventListener('click', function () {
        send('warn', { reason: App.val('au-reason') });
      });

      var reset = box.querySelector('#au-reset');
      if (reset) reset.addEventListener('click', function () {
        send('reset', {}, function (d2) {
          if (!d2 || !d2.recoveryCode) { UI.toast(T('admin.saved'), 'ok'); return; }
          UI.modal({
            title: T('admin.recovery'),
            icon: 'key',
            body: '<p class="muted">' + T('admin.recoveryHint') + '</p>' +
              '<div class="input mono" style="text-align:center;font-size:14px;user-select:all">' + UI.esc(d2.recoveryCode) + '</div>',
            actions: [{ label: T('common.close'), cls: 'btn-primary' }]
          });
        });
      });

      var ban = box.querySelector('#au-ban');
      if (ban) ban.addEventListener('click', function () {
        send('ban', { reason: App.val('au-reason'), days: Number(App.val('au-days')) || 0 });
      });

      var unban = box.querySelector('#au-unban');
      if (unban) unban.addEventListener('click', function () { send('unban'); });

      var muteBtn = box.querySelector('#au-mute');
      if (muteBtn) muteBtn.addEventListener('click', function () {
        var hours = Number(App.val('au-mute-hours')) || 0;
        Api.request('POST', '/api/admin/mute', {
          id: Number(u.id), hours: hours, reason: App.val('au-reason')
        }, function (e2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(hours > 0 ? T('admin.mutedOk', hours) : T('admin.unmutedOk'), 'ok');
          SoundFX.play('success');
          if (close) close();
          App.route();
        });
      });

      var permsSave = box.querySelector('#au-perms-save');
      if (permsSave) permsSave.addEventListener('click', function () {
        var picked = [];
        var boxes = box.querySelectorAll('.au-perm');
        for (var k = 0; k < boxes.length; k++) if (boxes[k].checked) picked.push(boxes[k].value);
        Api.request('POST', '/api/admin/user', {
          id: Number(u.id), action: 'perms', perms: picked
        }, function (e2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('admin.permsSaved'), 'ok');
          SoundFX.play('success');
          if (close) close();
          App.route();
        });
      });

      var purge = box.querySelector('#au-purge');
      if (purge) purge.addEventListener('click', function () {
        UI.confirm(T('admin.deleteForever'), T('admin.confirmPurge'), T('admin.deleteForever'), function () {
          send('purge', {}, function (d2) {
            UI.toast(T('admin.purged', (d2 && d2.records) || 0), 'ok');
            if (close) close();
            App.route();
          });
        }, true);
      });

      var badgeBoxes = box.querySelectorAll('.au-badge');
      for (var bbi = 0; bbi < badgeBoxes.length; bbi++) {
        badgeBoxes[bbi].addEventListener('change', function () {
          var input = this;
          input.disabled = true;
          Api.request('POST', '/api/admin/user', {
            id: Number(u.id), action: 'badge', badge: input.value, on: input.checked
          }, function (e2) {
            input.disabled = false;
            if (e2) { input.checked = !input.checked; UI.toast(Api.errorText(e2), 'err'); return; }
            UI.toast(T('admin.saved'), 'ok');
            SoundFX.play('success');
          });
        });
      }
    });
  }

  // ------------------------------------------------------------------- AI

  function adminAi(body) {
    Api.request('GET', '/api/admin/ai', null, function (err, data) {
      if (err) { body.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var c = data.config || {};
      var s = data.status || {};
      var personas = data.personas || [];
      var bots = data.bots || [];

      var personaOpts = function (selected) {
        var h = '<option value=""' + (!selected ? ' selected' : '') + '>' + T('admin.aiNone') + '</option>';
        for (var i = 0; i < personas.length; i++) {
          h += '<option value="' + UI.attr(personas[i]) + '"' + (selected === personas[i] ? ' selected' : '') + '>' + UI.esc(personas[i]) + '</option>';
        }
        return h;
      };
      var moodOpts = function (selected) {
        var moods = [['', T('admin.aiMoodNone')], ['happy', T('admin.aiHappy')], ['sad', T('admin.aiSad')], ['neutral', T('admin.aiNeutral')]];
        var h = '';
        for (var i = 0; i < moods.length; i++) {
          h += '<option value="' + moods[i][0] + '"' + (selected === moods[i][0] ? ' selected' : '') + '>' + UI.esc(moods[i][1]) + '</option>';
        }
        return h;
      };

      var html = '';

      html += '<div class="admin-grid">' +
        stat('robot', s.bots, T('admin.aiBots'), '') +
        stat('wand-magic-sparkles', s.actions, T('admin.aiActions'), '') +
        stat('pen', s.postsLastHour, T('admin.aiPostsHour'), '') +
        stat('comment', s.commentsLastHour, T('admin.aiCommentsHour'), '') +
        stat('heart', s.likesLastHour, T('admin.aiLikesHour'), '') +
        stat('triangle-exclamation', s.failed, T('admin.aiFailed'), s.failed > 0 ? 'warn' : 'ok') +
        '</div>';

      html += '<div class="card"><div class="card-h">' + UI.icon('robot') + ' ' + T('admin.aiTitle') +
        '<span class="right">' + (s.ready ? '<span class="badge online">' + UI.esc(s.providerLabel) + '</span>'
          : '<span class="badge err">' + UI.esc(s.providerLabel) + '</span>') + '</span></div>' +
        '<div class="card-b">' +
        '<div class="tiny muted" style="margin-bottom:8px">' + T('admin.aiLastAction') + ': ' +
        (s.lastAction ? UI.esc(s.lastAction) + ' · ' + UI.timeAgo(s.lastActionAt) : T('common.none')) + '</div>' +
        (s.lastError ? '<div class="alert err" style="margin-bottom:8px">' + UI.esc(s.lastError) + '</div>' : '') +
        '<div class="tiny muted">' + T('admin.aiImported') + ': ' + s.imported + ' · ' + T('admin.aiNext') + ': ' +
        (s.nextRun ? UI.timeAgo(s.nextRun) : '—') + ' · ' + T('admin.aiChain') + ': ' + s.chainPosts + ' ' + T('admin.aiPosts') + '</div>' +
        '</div></div>';

      html += '<div class="card"><div class="card-h">' + UI.icon('sliders') + ' ' + T('admin.aiConfig') + '</div><div class="card-b">';
      html += '<div class="settings-grid">';

      html += '<div class="settings-block"><h3>' + T('admin.aiProvider') + '</h3>' +
        '<div class="field"><label>' + T('admin.aiProvider') + '</label><select class="select" id="ai-provider">' +
        '<option value="off"' + (c.provider === 'off' ? ' selected' : '') + '>' + T('admin.aiOff') + '</option>' +
        '<option value="markov"' + (c.provider === 'markov' ? ' selected' : '') + '>' + T('admin.aiMarkov') + '</option>' +
        '<option value="openai"' + (c.provider === 'openai' ? ' selected' : '') + '>' + T('admin.aiOpenAI') + '</option>' +
        '</select></div>' +
        '<label class="check" style="margin-bottom:8px"><input type="checkbox" id="ai-enabled"' + (c.enabled ? ' checked' : '') + '> <span>' + T('admin.aiEnabled') + '</span></label>' +
        '<div class="field"><label>' + T('admin.aiEndpoint') + '</label><input class="input" id="ai-endpoint" value="' + UI.attr(c.endpoint) + '" placeholder="http://localhost:1234/v1/chat/completions"></div>' +
        '<div class="field"><label>' + T('admin.aiModel') + '</label><input class="input" id="ai-model" value="' + UI.attr(c.model) + '"></div>' +
        '<div class="field"><label>' + T('admin.aiKey') + '</label><input class="input" id="ai-key" type="password" placeholder="' + UI.attr(c.hasKey ? T('admin.aiKeySet') : '') + '" autocomplete="off"></div>' +
        '<div class="hint">' + T('admin.aiKeyHint') + '</div>' +
        '</div>';

      html += '<div class="settings-block"><h3>' + T('admin.aiBehaviour') + '</h3>' +
        '<div class="inline-fields">' +
        '<div class="field"><label>' + T('admin.aiInterval') + '</label><input class="input" id="ai-interval" type="number" min="30" value="' + c.intervalSec + '"></div>' +
        '<div class="field"><label>' + T('admin.aiMaxTokens') + '</label><input class="input" id="ai-tokens" type="number" min="16" value="' + c.maxTokens + '"></div></div>' +
        '<div class="inline-fields">' +
        '<div class="field"><label>' + T('admin.aiTemp') + '</label><input class="input" id="ai-temp" type="number" step="0.05" min="0" max="2" value="' + c.temperature + '"></div>' +
        '<div class="field"><label>' + T('admin.aiHumanTarget') + '</label><input class="input" id="ai-human" type="number" min="0" max="100" value="' + c.humanTargetPercent + '"></div></div>' +
        '<div class="sound-events" style="margin:6px 0 10px">' +
        '<label class="check"><input type="checkbox" id="ai-posts"' + (c.allowPosts ? ' checked' : '') + '> <span>' + T('admin.aiAllowPosts') + '</span></label>' +
        '<label class="check"><input type="checkbox" id="ai-comments"' + (c.allowComments ? ' checked' : '') + '> <span>' + T('admin.aiAllowComments') + '</span></label>' +
        '<label class="check"><input type="checkbox" id="ai-likes"' + (c.allowLikes ? ' checked' : '') + '> <span>' + T('admin.aiAllowLikes') + '</span></label>' +
        '<label class="check"><input type="checkbox" id="ai-messages"' + (c.allowMessages ? ' checked' : '') + '> <span>' + T('admin.aiAllowMessages') + '</span></label>' +
        '</div>' +
        '<div class="inline-fields">' +
        '<div class="field"><label>' + T('admin.aiPostsHour') + '</label><input class="input" id="ai-cap-posts" type="number" min="0" value="' + c.maxPostsPerHour + '"></div>' +
        '<div class="field"><label>' + T('admin.aiCommentsHour') + '</label><input class="input" id="ai-cap-comments" type="number" min="0" value="' + c.maxCommentsPerHour + '"></div></div>' +
        '<div class="inline-fields">' +
        '<div class="field"><label>' + T('admin.aiLikesHour') + '</label><input class="input" id="ai-cap-likes" type="number" min="0" value="' + c.maxLikesPerHour + '"></div>' +
        '<div class="field"><label>' + T('admin.aiMessagesHour') + '</label><input class="input" id="ai-cap-messages" type="number" min="0" value="' + c.maxMessagesPerHour + '"></div></div>' +
        '</div>';
      html += '</div>';

      html += '<div style="display:flex;gap:6px;flex-wrap:wrap;margin-top:10px">' +
        '<button class="btn btn-primary" id="ai-save">' + UI.icon('floppy-disk') + ' ' + T('common.save') + '</button>' +
        '<button class="btn" id="ai-test">' + UI.icon('plug-circle-check') + ' ' + T('admin.aiTest') + '</button>' +
        '<button class="btn" id="ai-step">' + UI.icon('forward-step') + ' ' + T('admin.aiStep') + '</button>' +
        '</div>';
      html += '</div></div>';

      html += '<div class="card"><div class="card-h">' + UI.icon('users-gear') + ' ' + T('admin.aiBots') +
        '<span class="right tiny muted">' + bots.length + '</span></div><div class="card-b flush">' +
        '<div class="table-wrap" style="max-height:520px"><table class="table"><thead><tr>' +
        '<th>' + T('auth.username') + '</th><th>' + T('admin.aiPersona') + '</th><th>' + T('admin.aiMood') + '</th>' +
        '<th>' + T('admin.aiStatusCol') + '</th><th></th></tr></thead><tbody>';
      if (!bots.length) {
        html += '<tr><td colspan="5"><div class="empty" style="padding:20px">' + UI.icon('robot') +
          '<b>' + T('admin.aiNoBots') + '</b><span>' + T('admin.aiNoBotsHint') + '</span></div></td></tr>';
      }
      for (var i = 0; i < bots.length; i++) {
        var b = bots[i];
        html += '<tr><td><div class="user-cell">' + UI.avatar(b, 22) +
          '<a href="#/u/' + encodeURIComponent(b.username) + '">' + UI.esc(b.displayName) + '</a></div></td>' +
          '<td><select class="select ai-bot-persona" data-id="' + b.id + '" style="padding:2px 20px 2px 6px;font-size:11px">' + personaOpts(b.persona) + '</select></td>' +
          '<td><select class="select ai-bot-mood" data-id="' + b.id + '" style="padding:2px 20px 2px 6px;font-size:11px">' + moodOpts(b.mood) + '</select></td>' +
          '<td><input class="input ai-bot-status" data-id="' + b.id + '" value="' + UI.attr(b.status) + '" style="font-size:11px;padding:3px 6px"></td>' +
          '<td><button class="btn btn-xs ai-bot-save" data-id="' + b.id + '">' + T('common.save') + '</button></td></tr>';
      }
      html += '</tbody></table></div></div></div>';

      body.innerHTML = html;

      var save = document.getElementById('ai-save');
      if (save) save.addEventListener('click', function () {
        var patch = {
          provider: App.val('ai-provider'),
          enabled: document.getElementById('ai-enabled').checked,
          endpoint: App.val('ai-endpoint'),
          model: App.val('ai-model'),
          intervalSec: Number(App.val('ai-interval')) || 180,
          maxTokens: Number(App.val('ai-tokens')) || 1200,
          temperature: Number(App.val('ai-temp')),
          humanTargetPercent: Number(App.val('ai-human')),
          allowPosts: document.getElementById('ai-posts').checked,
          allowComments: document.getElementById('ai-comments').checked,
          allowLikes: document.getElementById('ai-likes').checked,
          allowMessages: document.getElementById('ai-messages').checked,
          maxPostsPerHour: Number(App.val('ai-cap-posts')),
          maxCommentsPerHour: Number(App.val('ai-cap-comments')),
          maxLikesPerHour: Number(App.val('ai-cap-likes')),
          maxMessagesPerHour: Number(App.val('ai-cap-messages'))
        };
        var key = App.val('ai-key');
        if (key) patch.apiKey = key;
        save.disabled = true;
        Api.request('POST', '/api/admin/ai/config', patch, function (e2) {
          save.disabled = false;
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('settings.saved'), 'ok');
          SoundFX.play('success');
          App.route();
        });
      });

      var test = document.getElementById('ai-test');
      if (test) test.addEventListener('click', function () {
        test.disabled = true;
        test.innerHTML = UI.spinner() + ' ' + T('admin.aiTesting');
        Api.request('POST', '/api/admin/ai/test', {}, function (e2, d2) {
          test.disabled = false;
          test.innerHTML = UI.icon('plug-circle-check') + ' ' + T('admin.aiTest');
          if (e2) { UI.toast(T('admin.aiTestFail') + ': ' + (e2.message || Api.errorText(e2)), 'err'); return; }
          UI.toast(T('admin.aiTestOk') + ' · ' + d2.latencyMs + 'ms', 'ok');
          SoundFX.play('success');
        });
      });

      var step = document.getElementById('ai-step');
      if (step) step.addEventListener('click', function () {
        step.disabled = true;
        step.innerHTML = UI.spinner() + ' ' + T('admin.aiStepping');
        Api.request('POST', '/api/admin/ai/step', {}, function (e2, d2) {
          step.disabled = false;
          step.innerHTML = UI.icon('forward-step') + ' ' + T('admin.aiStep');
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(d2.result, 'info');
          App.route();
        });
      });

      var saves = body.querySelectorAll('.ai-bot-save');
      for (var k = 0; k < saves.length; k++) {
        saves[k].addEventListener('click', function () {
          var id = this.getAttribute('data-id');
          var persona = body.querySelector('.ai-bot-persona[data-id="' + id + '"]');
          var mood = body.querySelector('.ai-bot-mood[data-id="' + id + '"]');
          var status = body.querySelector('.ai-bot-status[data-id="' + id + '"]');
          var btn = this;
          btn.disabled = true;
          Api.request('POST', '/api/admin/ai/persona', {
            id: Number(id),
            persona: persona ? persona.value : '',
            mood: mood ? mood.value : '',
            status: status ? status.value : ''
          }, function (e2) {
            btn.disabled = false;
            if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
            UI.toast(T('settings.saved'), 'ok');
          });
        });
      }
    });
  }

  // -------------------------------------------------------------- settings

  function adminSettings(body) {
    Api.request('GET', '/api/admin/settings', null, function (err, data) {
      if (err) { body.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var s = data.site || {};
      var sec = data.security || {};
      var lim = data.limits || {};
      var srv = data.server || {};
      var ui = data.ui || {};
      var lg = data.logging || {};
      var st = data.storage || {};

      var field = function (id, label, value, type, extra) {
        return '<div class="field"><label>' + UI.esc(label) + '</label>' +
          '<input class="input" id="' + id + '" type="' + (type || 'text') + '" value="' + UI.attr(value) + '"' +
          (extra || '') + '></div>';
      };
      var check = function (id, label, on) {
        return '<label class="check" style="margin-bottom:6px"><input type="checkbox" id="' + id + '"' +
          (on ? ' checked' : '') + '> <span>' + UI.esc(label) + '</span></label>';
      };
      var select = function (id, label, options, selected) {
        var h = '<div class="field"><label>' + UI.esc(label) + '</label><select class="select" id="' + id + '">';
        for (var i = 0; i < options.length; i++) {
          var o = options[i];
          h += '<option value="' + UI.attr(o[0]) + '"' + (selected === o[0] ? ' selected' : '') + '>' + UI.esc(o[1]) + '</option>';
        }
        return h + '</select></div>';
      };

      var html = '<div class="card"><div class="card-h">' + UI.icon('sliders') + ' ' + T('admin.settings') +
        '<span class="right tiny muted">' + UI.esc(data.configPath || '') + '</span></div><div class="card-b">';
      html += '<div class="settings-grid">';

      // site
      html += '<div class="settings-block"><h3>' + T('admin.settingsSite') + '</h3>' +
        field('cfg-name', T('admin.siteName'), s.name) +
        field('cfg-short', T('admin.shortName'), s.shortName, 'text', ' maxlength="3"') +
        field('cfg-tagline', T('admin.tagline'), s.tagline) +
        field('cfg-desc', T('admin.description'), s.description) +
        field('cfg-base', T('admin.baseUrl'), s.baseUrl) +
        field('cfg-footer', T('admin.footer'), s.footer) +
        field('cfg-support', T('admin.supportEmail'), s.supportEmail, 'email') +
        '<div class="field"><label>' + T('admin.motd') + '</label><textarea class="textarea" id="cfg-motd" rows="3">' + UI.esc(s.motd) + '</textarea></div>' +
        select('cfg-lang', T('settings.language'), [['ru', 'Русский'], ['en', 'English'], ['uk', 'Українська'], ['lt', 'Lietuvių']], s.defaultLanguage) +
        select('cfg-theme', T('settings.theme'), [['light', T('theme.light')], ['dark', T('theme.dark')], ['oled', T('theme.oled')]], s.defaultTheme) +
        check('cfg-registration', T('admin.registrationOpen'), s.registration) +
        check('cfg-invite', T('admin.inviteOnly'), s.inviteOnly) +
        field('cfg-invitecode', T('admin.inviteCode'), s.inviteCode || '') +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.inviteCodeHint') + '</div>' +
        check('cfg-defaultsound', T('admin.defaultSound'), s.defaultSound !== false) +
        field('cfg-perip', T('admin.accountsPerIp'), s.accountsPerIp, 'number', ' min="0" max="100"') +
        check('cfg-firstadmin', T('admin.firstUserAdmin'), s.firstUserAdmin) +
        check('cfg-accountdelete', T('admin.allowAccountDelete'), s.allowAccountDelete !== false) +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.allowAccountDeleteHint') + '</div>' +
        '<hr>' +
        check('cfg-guest', T('admin.guestMode'), s.guestMode) +
        field('cfg-guestpass', T('admin.guestPassword'), s.guestPassword) +
        check('cfg-kiosk', T('admin.kioskMode'), s.kioskMode) +
        field('cfg-kioskidle', T('admin.kioskIdle'), s.kioskIdleSec, 'number', ' min="15" max="3600"') +
        '<div class="hint">' + T('admin.guestHint') + '</div>' +
        '</div>';

      // security
      html += '<div class="settings-block"><h3>' + T('admin.settingsSecurity') + '</h3>' +
        check('cfg-captcha', T('admin.captcha'), sec.requireCaptcha) +
        check('cfg-encrypt', T('admin.encryption'), sec.encryptApi) +
        check('cfg-adminprivate', T('admin.adminPrivateOnly'), sec.adminPrivateOnly) +
        check('cfg-hsts', T('admin.hsts'), sec.hsts) +
        check('cfg-external', T('admin.externalMedia'), sec.externalMedia) +
        '<hr>' +
        '<div class="tiny muted" style="margin-bottom:6px">' + T('admin.rolesHint') + '</div>' +
        check('cfg-rolechange', T('admin.allowRoleChange'), sec.allowRoleChange) +
        check('cfg-selfdemote', T('admin.allowSelfDemote'), sec.allowSelfDemote) +
        check('cfg-selfdelete', T('admin.allowSelfDelete'), sec.allowSelfDelete) +
        check('cfg-lastadmin', T('admin.protectLastAdmin'), sec.protectLastAdmin) +
        '<hr>' +
        '<div class="inline-fields">' +
        field('cfg-session', T('admin.sessionHours'), sec.sessionHours, 'number', ' min="1"') +
        field('cfg-failed', T('admin.maxFailedLogins'), sec.maxFailedLoginsPerIp, 'number', ' min="3"') +
        '</div>' +
        field('cfg-lock', T('admin.loginLockSeconds'), sec.loginLockSeconds, 'number', ' min="10"') +
        '</div>';

      // limits
      html += '<div class="settings-block"><h3>' + T('admin.settingsLimits') + '</h3>' +
        '<div class="inline-fields">' +
        field('cfg-rpm', T('admin.requestsPerMinute'), lim.requestsPerMinute, 'number', ' min="10"') +
        field('cfg-regph', T('admin.registrationsPerHour'), lim.registrationsPerHour, 'number', ' min="1"') +
        '</div><div class="inline-fields">' +
        field('cfg-postspm', T('admin.postsPer10Min'), lim.postsPer10Min, 'number', ' min="1"') +
        field('cfg-commentspm', T('admin.commentsPer10Min'), lim.commentsPer10Min, 'number', ' min="1"') +
        '</div>' +
        field('cfg-msgpm', T('admin.messagesPerMin'), lim.messagesPerMin, 'number', ' min="1"') +
        '<div class="inline-fields">' +
        field('cfg-likespm', T('admin.likesPerMin'), lim.likesPerMin, 'number', ' min="1"') +
        field('cfg-searchpm', T('admin.searchPerMin'), lim.searchPerMin, 'number', ' min="1"') +
        '</div>' +
        field('cfg-reportph', T('admin.reportsPerHour'), lim.reportsPerHour, 'number', ' min="1"') +
        '<div class="inline-fields">' +
        field('cfg-nameLen', T('admin.maxNameLength'), lim.maxNameLength, 'number', ' min="4"') +
        field('cfg-statusLen', T('admin.maxStatusLength'), lim.maxStatusLength, 'number', ' min="10"') +
        '</div><div class="inline-fields">' +
        field('cfg-bioLen', T('admin.maxBioLength'), lim.maxBioLength, 'number', ' min="0"') +
        field('cfg-userLen', T('admin.maxUsernameLength'), lim.maxUsernameLength, 'number', ' min="4"') +
        '</div>' +
        '<div class="inline-fields">' +
        field('cfg-postlen', T('admin.maxPostLength'), lim.maxPostLength, 'number', ' min="200"') +
        field('cfg-commentlen', T('admin.maxCommentLength'), lim.maxCommentLength, 'number', ' min="100"') +
        '</div><div class="inline-fields">' +
        field('cfg-msglen', T('admin.maxMessageLength'), lim.maxMessageLength, 'number', ' min="100"') +
        field('cfg-avatarkb', T('admin.maxAvatarKB'), lim.maxAvatarKB, 'number', ' min="16"') +
        '</div>' +
        field('cfg-imagekb', T('admin.maxPostImageKB'), lim.maxPostImageKB, 'number', ' min="64"') +
        field('cfg-msgimagekb', T('admin.maxMessageImageKB'), lim.maxMessageImageKB, 'number', ' min="64"') +
        '<div class="inline-fields">' +
        field('cfg-voicekb', T('admin.maxVoiceKB'), lim.maxVoiceKB, 'number', ' min="64"') +
        field('cfg-voicesec', T('admin.maxVoiceSec'), lim.maxVoiceSec, 'number', ' min="5"') +
        '</div>' +
        field('cfg-filekb', T('admin.maxFileKB'), lim.maxFileKB, 'number', ' min="64"') +
        field('cfg-revokemin', T('admin.messageRevokeMin'), lim.messageRevokeMin, 'number', ' min="0"') +
        '<div class="inline-fields">' +
        field('cfg-audiokb', T('admin.maxAudioKB'), lim.maxAudioKB, 'number', ' min="256"') +
        field('cfg-videokb', T('admin.maxVideoKB'), lim.maxVideoKB, 'number', ' min="256"') +
        '</div><div class="inline-fields">' +
        field('cfg-audiofiles', T('admin.maxAudioFiles'), lim.maxAudioFiles, 'number', ' min="1"') +
        field('cfg-videofiles', T('admin.maxVideoFiles'), lim.maxVideoFiles, 'number', ' min="1"') +
        '</div>' +
        field('cfg-msgvideokb', T('admin.maxMessageVideoKB'), lim.maxMessageVideoKB, 'number', ' min="64"') +
        '<hr>' +
        check('cfg-apps', T('admin.appsEnabled'), lim.appsEnabled) +
        '<div class="inline-fields">' +
        field('cfg-appkeys', T('admin.appStorageKeys'), lim.appStorageKeys, 'number', ' min="1" max="10000"') +
        field('cfg-appbytes', T('admin.appValueBytes'), lim.appValueBytes, 'number', ' min="64" max="65536"') +
        '</div>' +
        '<div class="hint">' + T('admin.appsHint') + '</div>' +
        '<hr>' +
        check('cfg-push', T('admin.pushEnabled'), lim.pushEnabled) +
        field('cfg-pushsubject', T('admin.pushSubject'), lim.pushSubject) +
        '<div class="inline-fields">' +
        field('cfg-pushttl', T('admin.pushTtl'), lim.pushTtlSec, 'number', ' min="60"') +
        field('cfg-pushmax', T('admin.pushMax'), lim.pushMaxPerUser, 'number', ' min="1" max="20"') +
        '</div>' +
        '<div class="hint">' + T('admin.pushHint') + '</div>' +
        '<div class="inline-fields">' +
        field('cfg-xfermb', T('admin.maxTransferMB'), lim.maxTransferMB, 'number', ' min="0" max="512"') +
        field('cfg-xferttl', T('admin.transferTtlMin'), lim.transferTtlMin, 'number', ' min="1" max="240"') +
        '</div>' +
        field('cfg-xferchunk', T('admin.transferChunkKB'), lim.transferChunkKB, 'number', ' min="32" max="2048"') +
        '<div class="hint">' + T('admin.transferHint') + '</div>' +
        field('cfg-editwin', T('admin.editWindow'), lim.editWindowMin, 'number', ' min="0"') +
        check('cfg-edithistory', T('admin.postEditHistory'), lim.postEditHistory !== false) +
        field('cfg-editskeep', T('admin.postEditsKeep'), lim.postEditsKeep, 'number', ' min="0" max="200"') +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.postEditHistoryHint') + '</div>' +
        field('cfg-fbph', T('admin.feedbackPerHour'), lim.feedbackPerHour, 'number', ' min="1"') +
        field('cfg-giftph', T('admin.giftPerHour'), lim.giftPerHour, 'number', ' min="0"') +
        field('cfg-giftmsg', T('admin.maxGiftMessage'), lim.maxGiftMessage, 'number', ' min="0"') +
        field('cfg-gamekb', T('admin.maxGameKB'), lim.maxGameKB, 'number', ' min="64"') +
        field('cfg-gamefiles', T('admin.maxGameFiles'), lim.maxGameFiles, 'number', ' min="0"') +
        field('cfg-storyhours', T('admin.storyHours'), lim.storyHours, 'number', ' min="1" max="168"') +
        field('cfg-storykb', T('admin.maxStoryKB'), lim.maxStoryKB, 'number', ' min="64"') +
        field('cfg-storyvideokb', T('admin.maxStoryVideoKB'), lim.maxStoryVideoKB, 'number', ' min="64"') +
        field('cfg-storyperday', T('admin.storyPerDay'), lim.storyPerDay, 'number', ' min="0"') +
        field('cfg-storycaption', T('admin.maxStoryCaption'), lim.maxStoryCaption, 'number', ' min="0"') +
        field('cfg-callmembers', T('admin.maxCallMembers'), lim.maxCallMembers, 'number', ' min="2"') +
        field('cfg-callstun', T('admin.callStun'), lim.callStun) +
        field('cfg-callturn', T('admin.callTurn'), lim.callTurn) +
        '<div class="inline-fields">' +
        field('cfg-callturnuser', T('admin.callTurnUser'), lim.callTurnUser) +
        field('cfg-callturnpass', T('admin.callTurnPass'), lim.callTurnPass) +
        '</div>' +
        select('cfg-callice', T('admin.callIcePolicy'),
          [['all', T('admin.callIceAll')], ['relay', T('admin.callIceRelay')]], lim.callIcePolicy) +
        '<div class="hint">' + T('admin.callTurnHint') + '</div>' +
        '</div>';

      // ui + logging + storage
      html += '<div class="settings-block"><h3>' + T('admin.settingsUi') + '</h3>' +
        '<div class="inline-fields">' +
        field('cfg-refresh', T('admin.refreshMs'), ui.refreshMs, 'number', ' min="1000"') +
        field('cfg-online', T('admin.onlineWindow'), ui.onlineWindowSec, 'number', ' min="30"') +
        '</div>' +
        field('cfg-themes', T('admin.allowThemes'), ui.allowThemes) +
        check('cfg-sounds', T('admin.allowSounds'), ui.allowSounds) +
        check('cfg-live', T('admin.liveNotifications'), ui.liveNotifications) +
        check('cfg-gifts', T('admin.giftsEnabled'), ui.giftsEnabled) +
        check('cfg-games', T('admin.gamesEnabled'), ui.gamesEnabled) +
        check('cfg-minigames', T('admin.miniGames'), ui.miniGames !== false) +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.miniGamesHint') + '</div>' +
        check('cfg-stories', T('admin.storiesEnabled'), ui.storiesEnabled) +
        check('cfg-stickers', T('admin.stickersEnabled'), ui.stickersEnabled !== false) +
        check('cfg-customstickers', T('admin.customStickers'), ui.customStickers !== false) +
        check('cfg-stickervip', T('admin.stickersVipOnly'), ui.stickersVipOnly !== false) +
        '<div class="inline-fields">' +
        field('cfg-stickerpacks', T('admin.stickerPacksPerUser'), ui.stickerPacksPerUser, 'number', ' min="0" max="100"') +
        field('cfg-stickersperpack', T('admin.stickersPerPack'), ui.stickersPerPack, 'number', ' min="1" max="300"') +
        field('cfg-stickerkb', T('admin.maxStickerKB'), ui.maxStickerKB, 'number', ' min="16" max="4096"') +
        '</div>' +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.stickersHint') + '</div>' +
        '<div class="inline-fields">' +
        field('cfg-schedmax', T('admin.scheduleMaxPerUser'), ui.scheduleMaxPerUser, 'number', ' min="1" max="200"') +
        field('cfg-scheddays', T('admin.scheduleMaxDays'), ui.scheduleMaxDays, 'number', ' min="1" max="365"') +
        field('cfg-schedtick', T('admin.scheduleTickSec'), ui.scheduleTickSec, 'number', ' min="1" max="600"') +
        '</div>' +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.scheduleHint') + '</div>' +
        select('cfg-skin', T('admin.skin'), (function () {
          var list = UI.skinList(), opts = [];
          for (var q = 0; q < list.length; q++) opts.push([list[q], T('skin.' + list[q])]);
          return opts;
        })(), ui.skin || 'branded') +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.skinHint') + '</div>' +
        check('cfg-skinlock', T('admin.skinLocked'), ui.skinLocked) +
        field('cfg-skinschedule', T('admin.skinSchedule'), ui.skinSchedule || '') +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.skinScheduleHint') + '</div>' +
        check('cfg-effects', T('admin.effectsEnabled'), ui.effectsEnabled !== false) +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.effectsHint') + '</div>' +
        (ui.gamesReady === false ? '<div class="alert warn" style="margin:6px 0">' + T('admin.gamesNoRuffle') + '</div>' : '') +
        field('cfg-notifywait', T('admin.notifyWait'), ui.notifyWaitSec, 'number', ' min="1" max="25"') +
        '<div style="margin-top:6px"><button class="btn btn-sm" id="cfg-notify-test">' + UI.icon('bell') + ' ' + T('admin.notifyTest') + '</button></div>' +
        '<hr><h3 style="margin-top:10px">' + T('admin.settingsLogging') + '</h3>' +
        select('cfg-loglevel', T('admin.logLevel'), [['Error', 'Error'], ['Warn', 'Warn'], ['Info', 'Info'], ['Debug', 'Debug'], ['Verbose', 'Verbose']], lg.level) +
        check('cfg-apitrace', T('admin.apiTrace'), lg.apiTrace) +
        '<div class="inline-fields">' +
        field('cfg-logmb', T('admin.logMaxFileMB'), lg.maxFileMB, 'number', ' min="1"') +
        field('cfg-logdays', T('admin.logRetention'), lg.retentionDays, 'number', ' min="0"') +
        '</div>' +
        '<hr><h3 style="margin-top:10px">' + T('admin.settingsStorage') + '</h3>' +
        '<div class="inline-fields">' +
        field('cfg-backupmin', T('admin.backupInterval'), st.backupIntervalMin, 'number', ' min="0"') +
        field('cfg-backupkeep', T('admin.backupKeep'), st.backupKeep, 'number', ' min="1"') +
        '</div>' +
        '<div class="inline-fields">' +
        field('cfg-cleandays', T('admin.storageCleanupDays'), ui.storageCleanupDays, 'number', ' min="0" max="3650"') +
        field('cfg-cleanmax', T('admin.storageCleanupMax'), ui.storageCleanupMax, 'number', ' min="1" max="5000"') +
        '</div>' +
        '<div class="hint" style="margin:-4px 0 8px">' + T('admin.storageCleanupHint') + '</div>' +
        field('cfg-debounce', T('admin.saveDebounce'), st.saveDebounceMs, 'number', ' min="100"') +
        check('cfg-readonly', T('admin.readOnlyOnError'), st.readOnlyOnError) +
        '</div>';

      // server (read only info + cookie + base path)
      html += '<div class="settings-block"><h3>' + T('admin.settingsServer') + '</h3>' +
        '<div class="tiny muted" style="margin-bottom:8px">' + T('admin.serverReadOnly') + '</div>' +
        '<div class="info-table" style="font-size:12px;margin-bottom:10px">' +
        '<div style="display:flex;justify-content:space-between;padding:3px 0"><span class="muted">' + T('admin.port') + '</span><b>' + srv.port + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:3px 0"><span class="muted">' + T('admin.adminPort') + '</span><b>' + srv.adminPort + '</b></div>' +
        '<div style="display:flex;justify-content:space-between;padding:3px 0"><span class="muted">' + T('admin.bind') + '</span><b>' + UI.esc(srv.bind) + '</b></div>' +
        '</div>' +
        field('cfg-basepath', T('admin.publicBasePath'), srv.publicBasePath) +
        select('cfg-cookie', T('admin.cookieSecure'), [['auto', T('admin.cookieAuto')], ['true', T('common.on')], ['false', T('common.off')]], srv.cookieSecure) +
        '</div>';

      html += '</div>';

      html += '<div style="display:flex;gap:6px;flex-wrap:wrap;margin-top:12px">' +
        '<button class="btn btn-primary" id="cfg-save">' + UI.icon('floppy-disk') + ' ' + T('common.save') + '</button>' +
        '<button class="btn" id="cfg-reload">' + UI.icon('rotate') + ' ' + T('admin.reload') + '</button>' +
        '<button class="btn" id="cfg-backup">' + UI.icon('box-archive') + ' ' + T('admin.backup') + '</button>' +
        '</div>';
      html += '</div></div>';

      body.innerHTML = html;

      var save = document.getElementById('cfg-save');
      save.addEventListener('click', function () {
        var payload = {
          site: {
            name: App.val('cfg-name'), shortName: App.val('cfg-short'),
            tagline: App.val('cfg-tagline'), description: App.val('cfg-desc'),
            baseUrl: App.val('cfg-base'), footer: App.val('cfg-footer'),
            supportEmail: App.val('cfg-support'), motd: App.val('cfg-motd'),
            defaultLanguage: App.val('cfg-lang'), defaultTheme: App.val('cfg-theme'),
            registration: document.getElementById('cfg-registration').checked,
            inviteOnly: document.getElementById('cfg-invite').checked,
            inviteCode: App.val('cfg-invitecode'),
            defaultSound: document.getElementById('cfg-defaultsound').checked,
            accountsPerIp: Number(App.val('cfg-perip')),
            firstUserAdmin: document.getElementById('cfg-firstadmin').checked,
            allowAccountDelete: document.getElementById('cfg-accountdelete').checked,
            guestMode: document.getElementById('cfg-guest').checked,
            guestPassword: App.val('cfg-guestpass'),
            kioskMode: document.getElementById('cfg-kiosk').checked,
            kioskIdleSec: Number(App.val('cfg-kioskidle'))
          },
          security: {
            requireCaptcha: document.getElementById('cfg-captcha').checked,
            encryptApi: document.getElementById('cfg-encrypt').checked,
            adminPrivateOnly: document.getElementById('cfg-adminprivate').checked,
            hsts: document.getElementById('cfg-hsts').checked,
            externalMedia: document.getElementById('cfg-external').checked,
            allowRoleChange: document.getElementById('cfg-rolechange').checked,
            allowSelfDemote: document.getElementById('cfg-selfdemote').checked,
            allowSelfDelete: document.getElementById('cfg-selfdelete').checked,
            protectLastAdmin: document.getElementById('cfg-lastadmin').checked,
            sessionHours: Number(App.val('cfg-session')),
            maxFailedLoginsPerIp: Number(App.val('cfg-failed')),
            loginLockSeconds: Number(App.val('cfg-lock'))
          },
          limits: {
            requestsPerMinute: Number(App.val('cfg-rpm')),
            registrationsPerHour: Number(App.val('cfg-regph')),
            postsPer10Min: Number(App.val('cfg-postspm')),
            commentsPer10Min: Number(App.val('cfg-commentspm')),
            messagesPerMin: Number(App.val('cfg-msgpm')),
            maxPostLength: Number(App.val('cfg-postlen')),
            maxCommentLength: Number(App.val('cfg-commentlen')),
            likesPerMin: Number(App.val('cfg-likespm')),
            searchPerMin: Number(App.val('cfg-searchpm')),
            reportsPerHour: Number(App.val('cfg-reportph')),
            maxNameLength: Number(App.val('cfg-nameLen')),
            maxStatusLength: Number(App.val('cfg-statusLen')),
            maxBioLength: Number(App.val('cfg-bioLen')),
            maxUsernameLength: Number(App.val('cfg-userLen')),
            maxMessageLength: Number(App.val('cfg-msglen')),
            maxMessageImageKB: Number(App.val('cfg-msgimagekb')),
            maxVoiceKB: Number(App.val('cfg-voicekb')),
            maxVoiceSec: Number(App.val('cfg-voicesec')),
            maxFileKB: Number(App.val('cfg-filekb')),
            messageRevokeMin: Number(App.val('cfg-revokemin')),
            maxAudioKB: Number(App.val('cfg-audiokb')),
            maxVideoKB: Number(App.val('cfg-videokb')),
            maxMessageVideoKB: Number(App.val('cfg-msgvideokb')),
            appsEnabled: document.getElementById('cfg-apps').checked,
            appStorageKeys: Number(App.val('cfg-appkeys')),
            appValueBytes: Number(App.val('cfg-appbytes')),
            pushEnabled: document.getElementById('cfg-push').checked,
            pushSubject: App.val('cfg-pushsubject'),
            pushTtlSec: Number(App.val('cfg-pushttl')),
            pushMaxPerUser: Number(App.val('cfg-pushmax')),
            maxTransferMB: Number(App.val('cfg-xfermb')),
            transferChunkKB: Number(App.val('cfg-xferchunk')),
            transferTtlMin: Number(App.val('cfg-xferttl')),
            maxAudioFiles: Number(App.val('cfg-audiofiles')),
            maxVideoFiles: Number(App.val('cfg-videofiles')),
            maxAvatarKB: Number(App.val('cfg-avatarkb')),
            maxPostImageKB: Number(App.val('cfg-imagekb')),
            editWindowMin: Number(App.val('cfg-editwin')),
            postEditHistory: document.getElementById('cfg-edithistory').checked,
            postEditsKeep: Number(App.val('cfg-editskeep')),
            feedbackPerHour: Number(App.val('cfg-fbph')),
            giftPerHour: Number(App.val('cfg-giftph')),
            maxGiftMessage: Number(App.val('cfg-giftmsg')),
            maxGameKB: Number(App.val('cfg-gamekb')),
            maxGameFiles: Number(App.val('cfg-gamefiles')),
            storyHours: Number(App.val('cfg-storyhours')),
            maxStoryKB: Number(App.val('cfg-storykb')),
            maxStoryVideoKB: Number(App.val('cfg-storyvideokb')),
            storyPerDay: Number(App.val('cfg-storyperday')),
            maxStoryCaption: Number(App.val('cfg-storycaption')),
            maxCallMembers: Number(App.val('cfg-callmembers')),
            callStun: App.val('cfg-callstun'),
            callTurn: App.val('cfg-callturn'),
            callTurnUser: App.val('cfg-callturnuser'),
            callTurnPass: App.val('cfg-callturnpass'),
            callIcePolicy: App.val('cfg-callice')
          },
          ui: {
            refreshMs: Number(App.val('cfg-refresh')),
            onlineWindowSec: Number(App.val('cfg-online')),
            allowThemes: App.val('cfg-themes'),
            allowSounds: document.getElementById('cfg-sounds').checked,
            liveNotifications: document.getElementById('cfg-live').checked,
            giftsEnabled: document.getElementById('cfg-gifts').checked,
            gamesEnabled: document.getElementById('cfg-games').checked,
            miniGames: document.getElementById('cfg-minigames').checked,
            storiesEnabled: document.getElementById('cfg-stories').checked,
            stickersEnabled: document.getElementById('cfg-stickers').checked,
            customStickers: document.getElementById('cfg-customstickers').checked,
            stickersVipOnly: document.getElementById('cfg-stickervip').checked,
            stickerPacksPerUser: Number(App.val('cfg-stickerpacks')),
            stickersPerPack: Number(App.val('cfg-stickersperpack')),
            maxStickerKB: Number(App.val('cfg-stickerkb')),
            scheduleMaxPerUser: Number(App.val('cfg-schedmax')),
            scheduleMaxDays: Number(App.val('cfg-scheddays')),
            scheduleTickSec: Number(App.val('cfg-schedtick')),
            skin: App.val('cfg-skin'),
            skinLocked: document.getElementById('cfg-skinlock').checked,
            skinSchedule: App.val('cfg-skinschedule'),
            effectsEnabled: document.getElementById('cfg-effects').checked,
            notifyWaitSec: Number(App.val('cfg-notifywait')),
            storageCleanupDays: Number(App.val('cfg-cleandays')),
            storageCleanupMax: Number(App.val('cfg-cleanmax'))
          },
          logging: {
            level: App.val('cfg-loglevel'),
            apiTrace: document.getElementById('cfg-apitrace').checked,
            maxFileMB: Number(App.val('cfg-logmb')),
            retentionDays: Number(App.val('cfg-logdays'))
          },
          storage: {
            backupIntervalMin: Number(App.val('cfg-backupmin')),
            backupKeep: Number(App.val('cfg-backupkeep')),
            saveDebounceMs: Number(App.val('cfg-debounce')),
            readOnlyOnError: document.getElementById('cfg-readonly').checked
          },
          server: {
            publicBasePath: App.val('cfg-basepath'),
            cookieSecure: App.val('cfg-cookie')
          }
        };
        save.disabled = true;
        Api.request('POST', '/api/admin/settings/save', payload, function (e2, d2) {
          save.disabled = false;
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('settings.saved'), 'ok');
          SoundFX.play('success');
          if (d2 && d2.warnings && d2.warnings.length) {
            UI.modal({
              title: T('admin.settings'),
              icon: 'circle-info',
              body: '<ul style="margin:0;padding-left:18px;font-size:12.5px">' +
                d2.warnings.map(function (w) { return '<li>' + UI.esc(w) + '</li>'; }).join('') + '</ul>',
              actions: [{ label: T('common.close'), cls: 'btn-primary' }]
            });
          }
          App.renderShell();
          App.route();
        });
      });

      document.getElementById('cfg-reload').addEventListener('click', function () {
        Api.request('POST', '/api/admin/reload', {}, function (e2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('admin.reloaded'), 'ok');
          App.route();
        });
      });

      document.getElementById('cfg-backup').addEventListener('click', function () {
        Api.request('POST', '/api/admin/backup', {}, function (e2, d2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('admin.backupDone') + ': ' + d2.path, 'ok');
        });
      });

      var ntBtn = document.getElementById('cfg-notify-test');
      if (ntBtn) ntBtn.addEventListener('click', function () {
        ntBtn.disabled = true;
        Api.request('POST', '/api/admin/notify-test', {}, function (e2) {
          ntBtn.disabled = false;
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          UI.toast(T('admin.notifyTestSent'), 'ok');
        });
      });
    });
  }

  function adminFeedback(body) {
    body.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('comment-dots') + ' ' + T('admin.feedback') +
      '<span class="right"><select class="select" id="fb-filter" style="width:auto;padding:3px 22px 3px 7px;font-size:11.5px">' +
      '<option value="">' + T('admin.fbAll') + '</option>' +
      '<option value="new" selected>' + T('admin.fbNew') + '</option>' +
      '<option value="read">' + T('admin.fbRead') + '</option>' +
      '<option value="closed">' + T('admin.fbClosed') + '</option>' +
      '</select></span></div><div class="card-b flush" id="adm-feedback">' + UI.spinner() + '</div></div>';

    var filter = document.getElementById('fb-filter');
    filter.addEventListener('change', function () { loadFeedback(filter.value); });
    loadFeedback('new');
  }

  function loadFeedback(status) {
    var box = document.getElementById('adm-feedback');
    if (!box) return;
    box.innerHTML = '<div class="center" style="padding:18px">' + UI.spinner() + '</div>';
    Api.request('GET', '/api/admin/feedback' + (status ? '?status=' + encodeURIComponent(status) : ''), null, function (err, data) {
      if (err) { box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var list = (data && data.items) || [];
      if (!list.length) {
        box.innerHTML = UI.empty('comment-dots', T('admin.fbEmpty'), T('admin.fbEmptyHint'));
        return;
      }
      var html = '';
      for (var i = 0; i < list.length; i++) {
        var f = list[i];
        var kindIcon = f.kind === 'bug' ? 'bug' : f.kind === 'idea' ? 'lightbulb' : 'comment';
        var badge = f.status === 'new' ? 'err' : f.status === 'read' ? 'warn' : 'ok';
        html += '<div class="fb-row" data-id="' + f.id + '">' +
          '<div class="fb-head"><span class="badge ' + badge + '">' + UI.icon(kindIcon) + ' ' +
          UI.esc(T('feedback.kind_' + f.kind)) + '</span>' +
          '<span class="tiny muted">#' + f.id + ' · ' + UI.formatDate(f.created, true) + '</span>' +
          (f.page ? '<span class="tiny muted">· ' + UI.esc(f.page) + '</span>' : '') +
          '<span class="right"><button class="btn btn-xs fb-read" data-id="' + f.id + '">' + T('admin.fbMarkRead') + '</button>' +
          '<button class="btn btn-xs btn-ok fb-close" data-id="' + f.id + '">' + T('admin.fbClose') + '</button>' +
          '<button class="btn btn-xs btn-danger fb-del" data-id="' + f.id + '">' + T('common.delete') + '</button></span></div>' +
          '<div class="fb-text">' + UI.nl2br(UI.esc(f.message)) + '</div>' +
          (f.contact ? '<div class="tiny muted">' + UI.icon('at') + ' ' + UI.esc(f.contact) + '</div>' : '') +
          (f.app ? '<div class="tiny muted fb-ua">' + UI.esc(f.app) + '</div>' : '') +
          (f.note ? '<div class="fb-note">' + UI.icon('note-sticky') + ' ' + UI.esc(f.note) + '</div>' : '') +
          '<div class="fb-note-box"><input class="input" id="fb-note-' + f.id + '" maxlength="1000" placeholder="' +
          UI.attr(T('admin.fbNoteHint')) + '">' +
          '<button class="btn btn-xs fb-note-save" data-id="' + f.id + '">' + T('common.save') + '</button></div>' +
          '</div>';
      }
      box.innerHTML = html;

      function send(id, payload, done) {
        payload.id = Number(id);
        Api.request('POST', '/api/admin/feedback/update', payload, function (e2) {
          if (e2) { UI.toast(Api.errorText(e2), 'err'); return; }
          if (done) done();
          loadFeedback(document.getElementById('fb-filter') ? document.getElementById('fb-filter').value : 'new');
        });
      }

      var reads = box.querySelectorAll('.fb-read');
      for (var r = 0; r < reads.length; r++)
        reads[r].addEventListener('click', function () { send(this.getAttribute('data-id'), { action: 'status', status: 'read' }); });

      var closes = box.querySelectorAll('.fb-close');
      for (var c = 0; c < closes.length; c++)
        closes[c].addEventListener('click', function () {
          var id = this.getAttribute('data-id');
          var note = document.getElementById('fb-note-' + id);
          send(id, { action: 'status', status: 'closed', note: note ? note.value : '' });
        });

      var saves = box.querySelectorAll('.fb-note-save');
      for (var s = 0; s < saves.length; s++)
        saves[s].addEventListener('click', function () {
          var id = this.getAttribute('data-id');
          var note = document.getElementById('fb-note-' + id);
          send(id, { action: 'status', status: '', note: note ? note.value : '' });
          UI.toast(T('settings.saved'), 'ok');
        });

      var dels = box.querySelectorAll('.fb-del');
      for (var d = 0; d < dels.length; d++)
        dels[d].addEventListener('click', function () {
          var id = this.getAttribute('data-id');
          UI.confirm(T('common.delete'), T('admin.fbDeleteConfirm'), T('common.delete'), function () {
            send(id, { action: 'delete' });
          }, true);
        });
    });
  }

  function adminReports(body) {
    body.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('flag') + ' ' + T('admin.reports') + '</div><div class="card-b flush" id="adm-reports">' + UI.spinner() + '</div></div>';
    Api.request('GET', '/api/admin/reports?status=open', null, function (err, data) {
      if (err) { document.getElementById('adm-reports').innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      document.getElementById('adm-reports').innerHTML = reportsHtml(data.reports || []);
      bindReportActions(document);
    });
  }

  function reportsHtml(reports) {
    if (!reports.length) return UI.empty('flag', T('admin.noReports'));
    var h = '';
    for (var i = 0; i < reports.length; i++) {
      var r = reports[i];
      var target = r.post ? ('<a href="#/post/' + r.post.id + '">' + UI.esc((r.post.body || '').substring(0, 120)) + '</a>') :
        r.user ? ('<a href="#/u/' + encodeURIComponent(r.user.username) + '">' + UI.esc(r.user.displayName) + '</a>') :
        r.stickerPack ? (function (pk) {
          var strip = '';
          for (var s = 0; s < (pk.preview || []).length; s++)
            strip += '<img class="sticker-thumb" src="' + UI.attr(UI.safeUrl(pk.preview[s])) + '" alt="">';
          return '<b>' + UI.esc(pk.name) + '</b> <span class="tiny muted">(' + pk.count + ')</span>' +
            '<div class="sticker-admin-previews" style="margin-top:4px">' + strip + '</div>';
        })(r.stickerPack) : ('#' + r.target);
      h += '<div class="notif"><span class="type">' + UI.icon('flag') + '</span><div class="notif-main">' +
        '<span class="who">#' + r.id + ' ' + UI.esc(r.type) + '</span> ' + target +
        '<div class="tiny muted" style="margin-top:3px">' + UI.esc(r.reason) + ' · ' + UI.timeAgo(r.created) + ' · ' + UI.esc(r.reporter ? r.reporter.displayName : '') + '</div>' +
        (r.status === 'open' ? '<div style="margin-top:5px"><button class="btn btn-xs btn-ok adm-close-report" data-id="' + r.id + '">' + T('admin.reportClose') + '</button></div>' : '<div class="tiny muted">closed</div>') +
        '</div></div>';
    }
    return h;
  }

  function bindReportActions(scope) {
    var bs = (scope || document).querySelectorAll('.adm-close-report');
    for (var i = 0; i < bs.length; i++) {
      if (bs[i].getAttribute('data-bound')) continue;
      bs[i].setAttribute('data-bound', '1');
      bs[i].addEventListener('click', function () {
        var id = this.getAttribute('data-id');
        UI.modal({
          title: T('admin.reportClose'),
          icon: 'flag',
          body: '<div class="field"><label>' + T('admin.note') + '</label><input class="input" id="rep-note"></div>',
          actions: [
            { label: T('common.cancel'), cls: 'btn-ghost' },
            {
              label: T('admin.close'), cls: 'btn-primary', onClick: function (box) {
                Api.request('POST', '/api/admin/report', { id: Number(id), note: box.querySelector('#rep-note').value }, function (err) {
                  if (err) { UI.toast(Api.errorText(err), 'err'); return; }
                  UI.toast(T('admin.saved'), 'ok');
                  App.route();
                });
              }
            }
          ]
        });
      });
    }
  }

  /// <summary>
  /// Moderation of uploaded sticker packs. Every pack, private ones included, with a
  /// preview strip and a report count: a private pack is exactly the kind of thing
  /// nobody reports and only staff can find. Deleting here also closes the reports
  /// against it and tells the owner why.
  /// </summary>
  function adminStickers(body) {
    var q = App.qs('q') || '';
    body.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('icons') + ' ' + T('admin.stickersTab') +
      '</div><div class="card-b">' +
      '<form id="adm-sticker-search" style="display:flex;gap:7px;margin-bottom:10px">' +
      '<input class="input" id="adm-sticker-q" type="search" value="' + UI.attr(q) +
      '" placeholder="' + UI.attr(T('admin.stickersSearch')) + '">' +
      '<button class="btn btn-primary" type="submit">' + T('common.search') + '</button></form>' +
      '<div id="adm-sticker-list">' + UI.spinner() + '</div></div></div>';
    document.getElementById('adm-sticker-search').addEventListener('submit', function (e) {
      e.preventDefault();
      var v = document.getElementById('adm-sticker-q').value.trim();
      App.go('#/admin/stickers' + (v ? '?q=' + encodeURIComponent(v) : ''));
    });
    loadAdminStickers(q, 0, false);
  }

  function loadAdminStickers(q, before, append) {
    var box = document.getElementById('adm-sticker-list');
    if (!box) return;
    Api.request('GET', '/api/admin/stickers?limit=30' + (before ? '&before=' + before : '') +
      (q ? '&q=' + encodeURIComponent(q) : ''), null, function (err, data) {
      if (err) { box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var packs = data.packs || [];
      if (!packs.length) {
        box.innerHTML = UI.empty('icons', T('admin.noStickerPacks'), T('admin.noStickerPacksHint'));
        return;
      }
      var html = '';
      for (var i = 0; i < packs.length; i++) {
        var p = packs[i];
        var owner = p.owner || {};
        var strip = '';
        for (var s = 0; s < (p.preview || []).length; s++) {
          strip += '<img class="sticker-thumb" src="' + UI.attr(UI.safeUrl(p.preview[s])) + '" alt="" loading="lazy">';
        }
        html += '<div class="sticker-admin-row">' +
          '<div class="sticker-admin-previews">' + (strip || '<span class="tiny muted">' + T('admin.emptyPack') + '</span>') + '</div>' +
          '<div class="sticker-admin-main">' +
          '<div class="sticker-admin-name">' + UI.esc(p.name) +
          (p.shared ? ' <span class="badge ok">' + T('stickers.shared') + '</span>' : '') +
          (p.reports ? ' <span class="badge err">' + UI.icon('flag') + ' ' + p.reports + '</span>' : '') +
          '</div>' +
          '<div class="tiny muted">' +
          '<a href="#/u/' + encodeURIComponent(owner.username || '') + '">' + UI.esc(owner.displayName || '?') + '</a>' +
          ' · ' + T('admin.stickerCount', p.count) + ' · ' + UI.timeAgo(p.created) + '</div>' +
          '</div>' +
          '<button class="btn btn-xs btn-danger adm-sticker-del" data-id="' + UI.attr(p.id) +
          '" data-name="' + UI.attr(p.name) + '">' + UI.icon('trash') + ' ' + T('common.delete') + '</button>' +
          '</div>';
      }
      if (data.hasMore) html += '<button class="load-more" id="adm-sticker-more">' + T('people.loadMore') + '</button>';
      if (append) box.insertAdjacentHTML('beforeend', html);
      else box.innerHTML = html;
      var btns = box.querySelectorAll('.adm-sticker-del');
      for (var b = 0; b < btns.length; b++) {
        btns[b].addEventListener('click', function () { adminDeletePack(this); });
      }
      var more = document.getElementById('adm-sticker-more');
      if (more) more.addEventListener('click', function () {
        more.parentNode.removeChild(more);
        loadAdminStickers(q, data.next, true);
      });
    });
  }

  function adminDeletePack(btn) {
    var id = btn.getAttribute('data-id');
    var name = btn.getAttribute('data-name');
    UI.modal({
      title: T('admin.stickerDelete'),
      icon: 'trash',
      body: '<div style="font-size:13px;line-height:1.55;margin-bottom:10px">' +
        UI.esc(T('admin.stickerDeleteHint', name)) + '</div>' +
        '<div class="field"><label>' + T('admin.stickerReason') + '</label>' +
        '<input class="input" id="adm-sticker-reason" maxlength="200" placeholder="' +
        UI.attr(T('admin.stickerReasonHint')) + '"></div>',
      actions: [
        { label: T('common.cancel'), cls: 'btn-ghost' },
        {
          label: T('common.delete'), cls: 'btn-danger', onClick: function (box) {
            var reason = box.querySelector('#adm-sticker-reason').value;
            Api.request('POST', '/api/admin/stickers/delete', { id: id, reason: reason }, function (err, data) {
              if (err) { UI.toast(Api.errorText(err), 'err'); return; }
              UI.toast(T('admin.stickerDeleted', (data && data.closedReports) || 0), 'ok');
              SoundFX.play('success');
              App.route();
            });
          }
        }
      ]
    });
  }

  function adminLogs(body) {
    body.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('terminal') + ' ' + T('admin.logs') +
      '<span class="right"><select class="select" id="log-level" style="width:auto;padding:2px 22px 2px 6px;font-size:11px"><option value="">' + T('common.all') + '</option><option value="error">E</option><option value="warn">W</option><option value="info">I</option><option value="debug">D</option></select> <button class="btn btn-xs" id="log-refresh">' + T('admin.refresh') + '</button></span></div>' +
      '<div class="card-b"><div class="log-box" id="log-box">' + UI.spinner() + '</div></div></div>';
    var level = '';
    document.getElementById('log-level').addEventListener('change', function () { level = this.value; loadLogs(0, level, true); });
    document.getElementById('log-refresh').addEventListener('click', function () { loadLogs(0, level, true); });
    loadLogs(0, level, true);
    state.adminLogs.timer = setInterval(function () {
      if (App.state.route !== 'admin') return;
      loadLogs(state.adminLogs.since || 0, level, false);
    }, 5000);
  }

  function loadLogs(since, level, reset) {
    var box = document.getElementById('log-box');
    if (!box) return;
    Api.request('GET', '/api/admin/logs?limit=200&since=' + (since || 0) + (level ? '&level=' + level : ''), null, function (err, data) {
      if (err) { if (reset) box.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
      var entries = data.entries || [];
      state.adminLogs.since = data.lastSeq || 0;
      if (reset) box.innerHTML = '';
      var html = '';
      for (var i = 0; i < entries.length; i++) {
        var e = entries[i];
        var lv = e.level || 'I';
        html += '<div class="log-line ' + UI.attr(lv) + '"><span class="lv">' + UI.esc(lv) + '</span> ' + UI.esc(e.time) + ' [' + UI.esc(e.category) + '] ' + UI.esc(e.message) + '</div>';
      }
      box.insertAdjacentHTML('beforeend', html);
      box.scrollTop = box.scrollHeight;
    });
  }

  function logHtml(entries) {
    if (!entries.length) return '<div class="tiny muted">' + T('common.none') + '</div>';
    var h = '<div class="log-box">';
    for (var i = 0; i < entries.length; i++) {
      var e = entries[i];
      h += '<div class="log-line ' + UI.attr(e.level) + '"><span class="lv">' + UI.esc(e.level) + '</span> ' + UI.esc(e.time) + ' [' + UI.esc(e.category) + '] ' + UI.esc(e.message) + '</div>';
    }
    return h + '</div>';
  }

  // ---------------------------------------------------------------- search

  views.search = function (main, r) {
    var q = App.qs('q') || '';
    var media = App.qs('media') || '';
    var sort = App.qs('sort') || 'recent';
    var author = App.qs('author') || '';
    var kind = App.qs('kind') || 'all';
    var since = App.qs('since') || '';
    var until = App.qs('until') || '';
    var next = 0;

    function filterUrl(extra) {
      var parts = [];
      if (q) parts.push('q=' + encodeURIComponent(q));
      if (media) parts.push('media=' + encodeURIComponent(media));
      if (sort && sort !== 'recent') parts.push('sort=' + encodeURIComponent(sort));
      if (author) parts.push('author=' + encodeURIComponent(author));
      if (kind && kind !== 'all') parts.push('kind=' + encodeURIComponent(kind));
      if (since) parts.push('since=' + encodeURIComponent(since));
      if (until) parts.push('until=' + encodeURIComponent(until));
      if (extra) parts.push(extra);
      return '#/search' + (parts.length ? '?' + parts.join('&') : '');
    }

    var html = '<div class="card"><div class="card-h">' + UI.icon('magnifying-glass') + ' ' + T('search.title') + '</div><div class="card-b">';
    html += '<form id="search-form" class="search-form">' +
      '<input class="input" id="search-q" type="search" value="' + UI.attr(q) + '" placeholder="' + UI.attr(T('search.placeholder')) + '" autocomplete="off">' +
      '<button class="btn btn-primary" type="submit">' + T('common.search') + '</button></form>';
    html += '<div class="search-filters">' +
      '<select class="select" id="search-media">' +
      '<option value=""' + (!media ? ' selected' : '') + '>' + T('search.anyMedia') + '</option>' +
      '<option value="image"' + (media === 'image' ? ' selected' : '') + '>' + T('search.withImage') + '</option>' +
      '<option value="video"' + (media === 'video' ? ' selected' : '') + '>' + T('search.withVideo') + '</option>' +
      '<option value="poll"' + (media === 'poll' ? ' selected' : '') + '>' + T('search.withPoll') + '</option>' +
      '<option value="text"' + (media === 'text' ? ' selected' : '') + '>' + T('search.textOnly') + '</option>' +
      '</select>' +
      '<select class="select" id="search-sort">' +
      '<option value="recent"' + (sort === 'recent' ? ' selected' : '') + '>' + T('search.sortRecent') + '</option>' +
      '<option value="popular"' + (sort === 'popular' ? ' selected' : '') + '>' + T('search.sortPopular') + '</option>' +
      '<option value="old"' + (sort === 'old' ? ' selected' : '') + '>' + T('search.sortOld') + '</option>' +
      '</select>' +
      '<input class="input" type="date" id="search-since" title="' + UI.attr(T('search.since')) + '" value="' + UI.attr(since) + '">' +
      '<input class="input" type="date" id="search-until" title="' + UI.attr(T('search.until')) + '" value="' + UI.attr(until) + '">' +
      (author ? '<a class="btn btn-sm" href="' + UI.attr(filterUrl('author=')) + '">' + UI.icon('user') + ' ' + T('search.clearAuthor') + '</a>' : '') +
      '</div></div></div>';

    // kind tabs: everything, then one tab per source
    var kinds = [
      ['all', 'search.everything', 'layer-group'],
      ['posts', 'search.posts', 'comments'],
      ['comments', 'search.comments', 'comment-dots'],
      ['messages', 'search.messages', 'envelope'],
      ['people', 'search.users', 'users'],
      ['groups', 'search.groups', 'people-group'],
      ['games', 'search.games', 'gamepad']
    ];
    html += '<div class="feed-tabs search-tabs">';
    for (var k = 0; k < kinds.length; k++) {
      html += '<a class="tab2' + (kind === kinds[k][0] ? ' active' : '') + '" href="' +
        UI.attr(filterUrl(kind === kinds[k][0] ? '' : 'kind=' + kinds[k][0])) + '">' +
        UI.icon(kinds[k][2]) + ' ' + T(kinds[k][1]) +
        '<span class="count' + (kind === 'all' ? ' hidden' : '') + '" data-count="' + kinds[k][0] + '"></span></a>';
    }
    html += '</div>';

    html += '<div id="search-body"></div>';
    main.innerHTML = html;
    var body = document.getElementById('search-body');

    document.getElementById('search-form').addEventListener('submit', function (e) {
      e.preventDefault();
      var v = document.getElementById('search-q').value.trim();
      q = v;
      App.go(filterUrl(''));
    });
    document.getElementById('search-media').addEventListener('change', function () {
      media = this.value;
      App.go(filterUrl(''));
    });
    document.getElementById('search-sort').addEventListener('change', function () {
      sort = this.value;
      App.go(filterUrl(''));
    });
    var sinceInput = document.getElementById('search-since');
    if (sinceInput) sinceInput.addEventListener('change', function () {
      since = this.value;
      App.go(filterUrl(''));
    });
    var untilInput = document.getElementById('search-until');
    if (untilInput) untilInput.addEventListener('change', function () {
      until = this.value;
      App.go(filterUrl(''));
    });

    if (!q && !media && !author && !since && !until) {
      body.innerHTML = '<div class="card"><div class="card-b">' + UI.empty('magnifying-glass', T('search.hint'), T('search.hintSub')) + '</div></div>';
      return;
    }

    body.innerHTML = '<div class="card"><div class="card-b center" style="padding:22px">' + UI.spinner() + '</div></div>';

    // ------------------------------------------------------ everything mode

    function commentRow(c) {
      var a = c.author || {};
      var p = c.postPreview || {};
      return '<a class="hit-row" href="#/post/' + (c.post || 0) + '">' +
        UI.avatar(a, 32) +
        '<div class="hit-main"><div class="hit-head">' + UI.esc(a.displayName || a.username || '?') +
        ' <span class="tiny muted">' + UI.timeAgo(c.created) + '</span></div>' +
        '<div class="hit-body">' + UI.esc(c.body) + '</div>' +
        (p.body ? '<div class="hit-context tiny muted">' + UI.icon('reply') + ' ' + UI.esc(p.body) + '</div>' : '') +
        '</div></a>';
    }

    function messageRow(m) {
      var u = m.with || {};
      return '<a class="hit-row" href="#/im/' + (u.id || 0) + '">' + UI.avatar(u, 32) +
        '<div class="hit-main"><div class="hit-head">' + (m.outgoing ? T('search.youWrote') + ' ' : '') +
        UI.esc(u.displayName || u.username || '?') +
        ' <span class="tiny muted">' + UI.timeAgo(m.created) + '</span></div>' +
        '<div class="hit-body">' + UI.esc(m.body) + '</div></div></a>';
    }

    function groupRow(g) {
      return '<a class="hit-row" href="#/group/' + g.id + '">' +
        UI.avatar({ id: g.id, displayName: g.name, avatar: g.avatar }, 32, false) +
        '<div class="hit-main"><div class="hit-head">' + UI.esc(g.name) +
        ' <span class="tiny muted">' + g.members + ' ' + T('groups.members') + '</span></div>' +
        (g.description ? '<div class="hit-body">' + UI.esc(g.description) + '</div>' : '') +
        '</div></a>';
    }

    function gameRow(g) {
      return '<a class="hit-row" href="#/game/' + g.id + '">' +
        '<span class="hit-icon">' + UI.icon('gamepad') + '</span>' +
        '<div class="hit-main"><div class="hit-head">' + UI.esc(g.title) +
        ' <span class="tiny muted">' + (g.plays || 0) + '</span></div>' +
        (g.description ? '<div class="hit-body">' + UI.esc(g.description) + '</div>' : '') +
        '</div></a>';
    }

    function section(title, icon, rows, more, emptyText) {
      if (!rows) return '';
      return '<div class="card"><div class="card-h">' + UI.icon(icon) + ' ' + title +
        (more ? '<span class="right tiny muted">' + T('search.more') + '</span>' : '') + '</div>' +
        '<div class="card-b flush">' + (rows || '<div class="tiny muted" style="padding:10px 12px">' +
          (emptyText || T('search.empty')) + '</div>') + '</div></div>';
    }

    function loadEverything() {
      var url = '/api/search/all?limit=8' + (q ? '&q=' + encodeURIComponent(q) : '') +
        (author ? '&author=' + encodeURIComponent(author) : '') +
        (since ? '&since=' + encodeURIComponent(since) : '') +
        (until ? '&until=' + encodeURIComponent(until) : '') +
        '&kind=' + encodeURIComponent(kind === 'all' ? 'all' : kind);
      Api.request('GET', url, null, function (err, data) {
        if (err) { body.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>'; return; }
        var counts = data.counts || {};
        var nodes = document.querySelectorAll('.search-tabs [data-count]');
        for (var n = 0; n < nodes.length; n++) {
          var key = nodes[n].getAttribute('data-count');
          var value = counts[key] || 0;
          nodes[n].textContent = value ? (value > 99 ? '99+' : value) : '';
          if (value) nodes[n].className = 'count';
        }

        var html = '';

        if (kind === 'all' || kind === 'people') {
          var people = '';
          var users = data.users || [];
          for (var u = 0; u < users.length; u++) people += actionCard(users[u]);
          html += section(T('search.users'), 'users', people, false);
        }

        if (kind === 'all' || kind === 'posts') {
          var posts = data.posts || [];
          if (kind === 'posts') {
            html += '<div class="card"><div class="card-h">' + UI.icon('comments') + ' ' + T('search.posts') +
              '<span class="right tiny muted">' + T('search.found', posts.length) + '</span></div>' +
              '<div class="card-b" id="search-posts"></div></div><div id="search-more"></div>';
          } else if (posts.length) {
            var ph = '';
            for (var p = 0; p < posts.length; p++) ph += App.postHtml(posts[p]);
            html += '<div class="card"><div class="card-h">' + UI.icon('comments') + ' ' + T('search.posts') +
              '<span class="right"><a href="' + UI.attr(filterUrl('kind=posts')) + '">' + T('search.allPosts') +
              '</a></span></div><div class="card-b" id="search-posts"></div></div>';
          }
        }

        if (kind === 'all' || kind === 'comments') {
          var comments = data.comments || [];
          var ch = '';
          for (var c = 0; c < comments.length; c++) ch += commentRow(comments[c]);
          html += section(T('search.comments'), 'comment-dots', ch, data.commentsMore);
        }

        if (kind === 'all' || kind === 'messages') {
          var messages = data.messages || [];
          var mh = '';
          for (var m = 0; m < messages.length; m++) mh += messageRow(messages[m]);
          html += section(T('search.messages'), 'envelope', mh, data.messagesMore, T('search.noMessages'));
        }

        if (kind === 'all' || kind === 'groups') {
          var groups = data.groups || [];
          var gh = '';
          for (var g = 0; g < groups.length; g++) gh += groupRow(groups[g]);
          html += section(T('search.groups'), 'people-group', gh, false);
        }

        if (kind === 'all' || kind === 'games') {
          var games = data.games || [];
          var gmh = '';
          for (var gm = 0; gm < games.length; gm++) gmh += gameRow(games[gm]);
          html += section(T('search.games'), 'gamepad', gmh, false);
        }

        if (!html) html = '<div class="card"><div class="card-b">' +
          UI.empty('magnifying-glass', T('search.empty'), T('search.emptyHint')) + '</div></div>';
        body.innerHTML = html;

        if (kind === 'posts' || (kind === 'all' && (data.posts || []).length)) {
          var list = document.getElementById('search-posts');
          var posts2 = data.posts || [];
          if (list) {
            var h2 = '';
            for (var i = 0; i < posts2.length; i++) h2 += App.postHtml(posts2[i]);
            list.innerHTML = h2;
            App.bindPosts(list);
          }
          next = posts2.length ? posts2[posts2.length - 1].id : 0;
          var moreBox = document.getElementById('search-more');
          if (moreBox && data.postsMore) {
            moreBox.innerHTML = '<button type="button" class="load-more" id="search-load">' +
              T('feed.loadMore') + '</button>';
            var lb = document.getElementById('search-load');
            if (lb) lb.addEventListener('click', function () { lb.disabled = true; loadPosts(true); });
          }
        }

        App.bindFriendActions(body);
      });
    }

    // ---------------------------------------------------------- posts mode

    function loadPosts(more) {
      var url = '/api/search/posts?limit=20' + (q ? '&q=' + encodeURIComponent(q) : '') +
        (media ? '&media=' + encodeURIComponent(media) : '') +
        (sort ? '&sort=' + encodeURIComponent(sort) : '') +
        (author ? '&author=' + encodeURIComponent(author) : '') +
        (since ? '&since=' + encodeURIComponent(since) : '') +
        (until ? '&until=' + encodeURIComponent(until) : '') +
        (more && next ? '&before=' + encodeURIComponent(next) : '');
      Api.request('GET', url, null, function (err, data) {
        if (err) {
          body.innerHTML = '<div class="alert err">' + UI.esc(Api.errorText(err)) + '</div>';
          return;
        }
        var posts = data.posts || [];
        if (!more) {
          body.innerHTML = '<div class="card"><div class="card-h">' + UI.icon('comments') + ' ' + T('search.posts') +
            '<span class="right tiny muted">' + T('search.found', posts.length) + '</span></div>' +
            '<div class="card-b" id="search-posts">' + (posts.length ? '' : UI.empty('magnifying-glass', T('search.empty'))) + '</div></div>' +
            '<div id="search-more"></div>';
        }
        var list = document.getElementById('search-posts');
        if (!list) return;
        var h = '';
        for (var i = 0; i < posts.length; i++) h += App.postHtml(posts[i]);
        list.insertAdjacentHTML('beforeend', h);
        App.bindPosts(list);
        next = data.next || 0;
        var moreBox = document.getElementById('search-more');
        if (moreBox) {
          moreBox.innerHTML = data.hasMore
            ? '<button type="button" class="load-more" id="search-load">' + T('feed.loadMore') + '</button>' : '';
          var b = document.getElementById('search-load');
          if (b) b.addEventListener('click', function () { loadPosts(true); });
        }
      });
    }

    if (kind === 'posts' && (media || sort !== 'recent')) loadPosts(false);
    else loadEverything();
  };

  // start once every view is registered
  App.init();
})();
