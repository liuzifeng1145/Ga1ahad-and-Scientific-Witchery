/* GASW official site — small, dependency-free enhancements. */
(() => {
  'use strict';

  const $ = (sel, root = document) => root.querySelector(sel);
  const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];

  /* Header state */
  const head = $('.site-head');
  const onScroll = () => head && head.classList.toggle('is-scrolled', window.scrollY > 12);
  onScroll();
  window.addEventListener('scroll', onScroll, { passive: true });

  /* Scroll reveals */
  const reveals = $$('.reveal');
  if ('IntersectionObserver' in window && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
    const io = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (entry.isIntersecting) {
          entry.target.classList.add('in');
          io.unobserve(entry.target);
        }
      }
    }, { rootMargin: '0px 0px -8% 0px', threshold: 0.08 });
    reveals.forEach((el) => io.observe(el));
  } else {
    reveals.forEach((el) => el.classList.add('in'));
  }

  /* Background music: autoplay when allowed, first-gesture fallback. */
  const bgm = $('#bgm');
  const audio = $('#bgmAudio');
  if (bgm && audio) {
    const sub = $('#bgmSub');
    const use = bgm.querySelector('.bgm-icon use');
    const lang = (document.documentElement.lang || 'zh-CN').toLowerCase();
    const copy = lang.startsWith('en')
      ? { idle: 'Mili · click to play', play: 'Mili · now playing', title: 'Background music' }
      : { idle: 'Mili · 点击播放', play: 'Mili · 正在播放', title: '背景音乐' };

    let playing = false;
    let playPending = false;
    let autoAttempted = false;
    let fadeTimer = null;

    const setIcon = (isPlaying) => {
      if (use) use.setAttribute('href', isPlaying ? '#i-pause' : '#i-play');
    };

    const fadeTo = (target, ms) => {
      clearInterval(fadeTimer);
      const from = audio.volume;
      const start = performance.now();
      fadeTimer = setInterval(() => {
        const t = Math.min(1, (performance.now() - start) / ms);
        audio.volume = Math.max(0, Math.min(1, from + (target - from) * t));
        if (t >= 1) clearInterval(fadeTimer);
      }, 30);
    };

    const paint = () => {
      bgm.classList.toggle('is-playing', playing);
      bgm.setAttribute('aria-pressed', playing ? 'true' : 'false');
      bgm.setAttribute('aria-label', `${copy.title}：${copy.play}`);
      if (sub) sub.textContent = playing ? copy.play : copy.idle;
      if (!playing) bgm.classList.remove('has-lyric');
      setIcon(playing);
    };

    const play = async () => {
      if (playing || playPending) return;
      playPending = true;
      audio.volume = 0;
      try {
        await audio.play();
        playing = true;
        paint();
        fadeTo(0.42, 900);
      } catch {
        playing = false;
        paint();
      } finally {
        playPending = false;
      }
    };

    const pause = () => {
      playing = false;
      paint();
      fadeTo(0, 450);
      setTimeout(() => { if (!playing) audio.pause(); }, 470);
    };

    /* LRC-synced lyrics: active line, auto-scroll, click-to-seek. */
    const lyricEls = $$('.lyric-line');
    const lyricTimes = lyricEls.map((el) => Number(el.dataset.t) || 0);
    const lyricBox = $('#lyricsScroll');
    const lyricNow = $('#lyricsNow');
    const idleNow = lyricNow ? lyricNow.textContent : '';
    let lyricIdx = -1;

    const findLyric = (t) => {
      let lo = 0, hi = lyricTimes.length - 1, ans = -1;
      while (lo <= hi) {
        const mid = (lo + hi) >> 1;
        if (lyricTimes[mid] <= t) { ans = mid; lo = mid + 1; } else { hi = mid - 1; }
      }
      return ans;
    };

    const setLyric = (t, scroll = true) => {
      if (!lyricEls.length) return;
      const i = findLyric(t);
      if (i === lyricIdx) return;
      if (lyricIdx >= 0) lyricEls[lyricIdx].classList.remove('is-active');
      lyricIdx = i;
      if (i >= 0) lyricEls[i].classList.add('is-active');
      const textEl = i >= 0 ? lyricEls[i].querySelector('.lyric-text') : null;
      const trEl = i >= 0 ? lyricEls[i].querySelector('.lyric-tr') : null;
      const text = i >= 0 ? ((textEl ? textEl.textContent : lyricEls[i].textContent).trim() || '♪') : '';
      const tr = trEl ? trEl.textContent.trim() : '';
      const isZh = lang.startsWith('zh');
      if (lyricNow) {
        if (i >= 0 && text) {
          lyricNow.textContent = '';
          const en = document.createElement('span');
          en.className = 'now-en';
          en.textContent = text;
          lyricNow.appendChild(en);
          if (isZh && tr) {
            const cn = document.createElement('span');
            cn.className = 'now-tr';
            cn.textContent = tr;
            lyricNow.appendChild(cn);
          }
        } else {
          lyricNow.textContent = idleNow;
        }
      }
      if (sub) {
        if (playing && text) {
          sub.textContent = isZh && tr ? tr : text;
          bgm.classList.add('has-lyric');
        } else if (!playing) {
          sub.textContent = copy.idle;
          bgm.classList.remove('has-lyric');
        }
      }
      if (scroll && i >= 0 && lyricBox) {
        const line = lyricEls[i];
        lyricBox.scrollTo({
          top: Math.max(0, line.offsetTop - lyricBox.clientHeight / 2 + line.offsetHeight / 2),
          behavior: 'smooth',
        });
      }
    };

    audio.addEventListener('timeupdate', () => { if (playing) setLyric(audio.currentTime); });
    audio.addEventListener('seeked', () => setLyric(audio.currentTime, false));
    lyricEls.forEach((el) => {
      if (el.classList.contains('is-gap')) return;
      el.tabIndex = 0;
      el.setAttribute('role', 'button');
      const seek = () => {
        const t = Number(el.dataset.t) || 0;
        try { audio.currentTime = t; } catch { }
        setLyric(t, true);
        if (!playing) play().then(() => setLyric(audio.currentTime, false));
      };
      el.addEventListener('click', seek);
      el.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); seek(); }
      });
    });

    bgm.addEventListener('click', () => (playing ? pause() : play()));
    audio.addEventListener('ended', () => { playing = false; paint(); });
    paint();

    /* Try to start on load. Browsers may reject audible autoplay; in that
       case the first pointer/key gesture starts the track. */
    const autoTry = () => {
      if (autoAttempted) return;
      autoAttempted = true;
      if (!playing) play();
    };
    if (audio.readyState >= 2) autoTry();
    else audio.addEventListener('canplay', autoTry, { once: true });
    setTimeout(autoTry, 800);
    const unlockAudio = () => { if (!playing) play(); };
    document.addEventListener('pointerdown', unlockAudio, { once: true, passive: true });
    document.addEventListener('keydown', unlockAudio, { once: true });
  }

  /* Page transition: View Transitions when available, opacity fallback otherwise.
     This is the same navigation animation language as the main site. */
  if (!('startViewTransition' in document)) {
    document.addEventListener('click', (e) => {
      const a = e.target.closest && e.target.closest('a');
      if (!a) return;
      const href = a.getAttribute('href') || '';
      if (!href || href.charAt(0) === '#' || a.target === '_blank' || /^(https?:)?\/\//.test(href)) return;
      e.preventDefault();
      document.documentElement.classList.add('page-leave');
      setTimeout(() => { location.href = href; }, 500);
    });
    window.addEventListener('pageshow', () => document.documentElement.classList.remove('page-leave'));
  }

  /* Direct-download links: Gitee serves APK attachments with a zip MIME type,
     which makes some browsers save them as *.apk.zip. Fetch the same Gitee URL
     with CORS and hand the browser an explicit .apk filename instead. */
  document.addEventListener('click', async (e) => {
    const a = e.target.closest && e.target.closest('a[data-direct-download]');
    if (!a) return;
    e.preventDefault();
    const name = a.getAttribute('download') || 'GASW-android-0.2.apk';
    try {
      const res = await fetch(a.href, { mode: 'cors', credentials: 'omit' });
      if (!res.ok) throw new Error('HTTP ' + res.status);
      const blob = await res.blob();
      const url = URL.createObjectURL(new Blob([blob], { type: 'application/vnd.android.package-archive' }));
      const dl = document.createElement('a');
      dl.href = url;
      dl.download = name;
      document.body.appendChild(dl);
      dl.click();
      dl.remove();
      setTimeout(() => URL.revokeObjectURL(url), 15000);
    } catch (_) {
      location.href = a.href;
    }
  });

  /* Footer year */
  const year = $('#year');
  if (year) year.textContent = String(new Date().getFullYear());
})();
