/* Language and download choice of an edition's page. The HTML is complete without this file; it only switches the
   language in place and puts the visitor's own system first. Order of the language: ?lang=, then the visitor's own
   earlier choice (localStorage, which may be blocked), then the language of the page's own address (/de/ ...), then
   the first match in navigator.languages, else English. */
(function () {
  "use strict";
  var node = document.getElementById("tcge-data");
  if (!node || !window.JSON) return;
  var data = JSON.parse(node.textContent);
  var root = document.documentElement;
  var KEY = "tcge-lang";

  function remembered() { try { return window.localStorage.getItem(KEY); } catch (e) { return null; } }
  function remember(lang) { try { window.localStorage.setItem(KEY, lang); } catch (e) { /* blocked: the choice lasts for this page */ } }

  function match(tag) {
    if (!tag) return null;
    var t = String(tag).toLowerCase().replace(/_/g, "-");
    for (var i = 0; i < data.langs.length; i++) if (data.langs[i].toLowerCase() === t) return data.langs[i];
    if (/^zh(-hans)?(-cn|-sg|-my)?$/.test(t) || /^zh-hans-/.test(t)) return "zh-Hans";
    if (/^zh(-|$)/.test(t)) return null; /* Traditional Chinese has no page of its own: try the next language */
    var base = t.split("-")[0];
    return base !== "zh" && data.langs.indexOf(base) >= 0 ? base : null;
  }

  function query() {
    var m = /[?&]lang=([^&#]*)/.exec(window.location.search);
    return m ? decodeURIComponent(m[1]) : null;
  }

  function choose() {
    var lang = match(query()) || match(remembered()) || match(root.getAttribute("data-page-lang"));
    if (lang) return lang;
    var list = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language];
    for (var i = 0; i < list.length; i++) { lang = match(list[i]); if (lang) return lang; }
    return "en";
  }

  function each(selector, fn) { Array.prototype.forEach.call(document.querySelectorAll(selector), fn); }

  function system() {
    var ua = navigator.userAgent || "";
    var platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || "";
    if (/android/i.test(ua) || /android/i.test(platform)) return "android";
    if (/iphone|ipad|ipod/i.test(ua) || (/mac/i.test(platform) && navigator.maxTouchPoints > 1)) return "ios";
    if (/win/i.test(platform) || /windows/i.test(ua)) return "windows";
    if (/mac/i.test(platform) || /mac os x/i.test(ua)) return "macos";
    /* A Chromebook calls itself Linux as well, but runs none of the packages just like that: it gets the list. */
    if (/\bcros\b/i.test(ua)) return "";
    if (/linux|x11/i.test(platform + " " + ua)) return "linux";
    return "";
  }

  function arm() { return /aarch64|arm64|armv[89]/i.test((navigator.platform || "") + " " + (navigator.userAgent || "")); }

  /* The main button's words and, beside them, the sign of the system it downloads for. */
  function caption(button, key, strings, system) {
    var words = button.querySelector("[data-t]"), sign = button.querySelector(".os");
    words.setAttribute("data-t", key);
    words.textContent = strings[key];
    if (system) { sign.querySelector("use").setAttribute("href", "#os-" + system); sign.removeAttribute("hidden"); }
    else sign.setAttribute("hidden", "");
  }

  function arrangeDownloads(strings) {
    var list = document.querySelector(".packages");
    if (!list) return;
    var mine = system();
    var first = null;
    /* Linux on an ARM machine says so; a system with one package has nothing to choose. */
    if (mine === "linux" && arm()) first = list.querySelector('[data-system="linux"][data-arch="arm64"]');
    if (mine && !first) first = list.querySelector('[data-system="' + mine + '"]');
    each(".package", function (item) { item.classList.toggle("first", item === first); });
    var none = document.querySelector(".none-here");
    if (none) none.hidden = !!first || !mine;
    var primary = document.getElementById("primary");
    if (first) {
      list.insertBefore(first, list.firstChild);
      if (primary) {
        primary.href = first.querySelector("a.button").getAttribute("href");
        caption(primary, "download_for_" + mine, strings, mine);
      }
    } else if (primary) {
      primary.href = "#download";
      caption(primary, "nav_download", strings, "");
    }
  }

  function apply(lang) {
    var strings = data.strings[lang];
    if (!strings) return;
    root.lang = lang;
    document.title = strings.title;
    var description = document.querySelector('meta[name="description"]');
    if (description) description.setAttribute("content", strings.description);
    each("[data-t]", function (el) { var s = strings[el.getAttribute("data-t")]; if (s !== undefined) el.textContent = s; });
    each("[data-t-alt]", function (el) { var s = strings[el.getAttribute("data-t-alt")]; if (s !== undefined) el.alt = s; });
    each("[data-t-label]", function (el) { var s = strings[el.getAttribute("data-t-label")]; if (s !== undefined) el.setAttribute("aria-label", s); });
    each("picture[data-shot]", function (pic) {
      var base = data.root + "shots/" + lang + "/" + pic.getAttribute("data-shot");
      var source = pic.querySelector("source");
      if (source) source.srcset = base + "-phone.webp";
      pic.querySelector("img").src = base + ".webp";
    });
    each("[data-size]", function (el) {
      var mb = Number(el.getAttribute("data-size")) / 1e6;
      el.textContent = new Intl.NumberFormat(lang, { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(mb) + " MB";
    });
    each(".langs a[data-lang]", function (a) {
      if (a.getAttribute("data-lang") === lang) a.setAttribute("aria-current", "true"); else a.removeAttribute("aria-current");
    });
    each("#video video", function (video) {
      var base = data.root + "video/" + lang + "/", source = video.querySelector("source");
      if (source.getAttribute("src") === base + "trailer.mp4") return;
      video.poster = base + "poster.webp";
      source.src = base + "trailer.mp4";
      video.load(); /* a switch of the language starts the other film from its beginning; it still waits for play */
    });
    arrangeDownloads(strings);
  }

  each(".langs a[data-lang]", function (a) {
    a.addEventListener("click", function (event) {
      var lang = a.getAttribute("data-lang");
      event.preventDefault();
      remember(lang);
      apply(lang);
      try { window.history.replaceState(null, "", window.location.pathname + "?lang=" + encodeURIComponent(lang) + window.location.hash); } catch (e) { /* file: pages */ }
    });
  });
  /* The film: a big button until it starts, and the button of the first screen starts it. Only a click ever does. */
  var film = document.querySelector("#video video"), knob = document.querySelector("#video .bigplay"), watch = document.getElementById("watch");
  if (film && knob) {
    var start = function () { var going = film.play(); if (going && going.catch) going.catch(function () { knob.hidden = false; }); };
    knob.hidden = false;
    film.addEventListener("play", function () { knob.hidden = true; });
    film.addEventListener("ended", function () { knob.hidden = false; });
    film.addEventListener("emptied", function () { knob.hidden = false; });
    knob.addEventListener("click", function () { start(); film.focus(); });
    if (watch) watch.addEventListener("click", start);
  }
  apply(choose());
})();
