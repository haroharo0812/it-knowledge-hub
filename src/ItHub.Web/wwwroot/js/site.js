/* サイト共通のふるまい。外部ライブラリなしで動く範囲に留める。 */
(function () {
    'use strict';

    // --- 配色テーマ(ダーク / ライト) ---------------------------------
    var STORAGE_KEY = 'ithub.theme';

    function applyTheme(theme) {
        if (theme === 'light') {
            document.documentElement.setAttribute('data-theme', 'light');
        } else {
            document.documentElement.removeAttribute('data-theme');
        }
        document.querySelectorAll('[data-theme-toggle]').forEach(function (btn) {
            btn.textContent = theme === 'light' ? '☾' : '☀';
            btn.setAttribute('aria-label', theme === 'light' ? 'ダークテーマに切り替え' : 'ライトテーマに切り替え');
        });
    }

    function currentTheme() {
        try {
            return localStorage.getItem(STORAGE_KEY) || 'dark';
        } catch (e) {
            return 'dark';
        }
    }

    document.addEventListener('DOMContentLoaded', function () {
        applyTheme(currentTheme());

        document.querySelectorAll('[data-theme-toggle]').forEach(function (btn) {
            btn.addEventListener('click', function () {
                var next = currentTheme() === 'light' ? 'dark' : 'light';
                try { localStorage.setItem(STORAGE_KEY, next); } catch (e) { /* 保存できなくても表示は切り替える */ }
                applyTheme(next);
            });
        });

        // --- モバイルのナビゲーション開閉 ------------------------------
        var toggle = document.querySelector('[data-nav-toggle]');
        var nav = document.querySelector('[data-nav]');
        if (toggle && nav) {
            toggle.addEventListener('click', function () {
                nav.classList.toggle('open');
                toggle.setAttribute('aria-expanded', nav.classList.contains('open') ? 'true' : 'false');
            });
        }

        // --- クリップボードへコピー ------------------------------------
        document.querySelectorAll('[data-copy]').forEach(function (btn) {
            btn.addEventListener('click', function () {
                var text = btn.getAttribute('data-copy');
                var done = function () {
                    var original = btn.textContent;
                    btn.textContent = 'コピーしました';
                    setTimeout(function () { btn.textContent = original; }, 1600);
                };
                if (navigator.clipboard && window.isSecureContext) {
                    navigator.clipboard.writeText(text).then(done, fallback);
                } else {
                    fallback();
                }
                function fallback() {
                    var ta = document.createElement('textarea');
                    ta.value = text;
                    ta.style.position = 'fixed';
                    ta.style.opacity = '0';
                    document.body.appendChild(ta);
                    ta.select();
                    try { document.execCommand('copy'); done(); } catch (e) { /* 手動コピーに任せる */ }
                    document.body.removeChild(ta);
                }
            });
        });

        // --- 記事本文の見出しに id を振り、目次から飛べるようにする -----
        var prose = document.querySelector('[data-prose]');
        if (prose) {
            prose.querySelectorAll('h2, h3').forEach(function (h) {
                if (!h.id) { h.id = slugify(h.textContent); }
            });
        }

        // --- 破壊的な操作の確認 ----------------------------------------
        document.querySelectorAll('[data-confirm]').forEach(function (el) {
            el.addEventListener('click', function (ev) {
                if (!window.confirm(el.getAttribute('data-confirm'))) {
                    ev.preventDefault();
                }
            });
        });

        // --- 絞り込みフォームの自動送信 --------------------------------
        document.querySelectorAll('[data-autosubmit]').forEach(function (el) {
            el.addEventListener('change', function () {
                var form = el.closest('form');
                if (form) { form.submit(); }
            });
        });
    });

    // C# 側 Slugger.ToSlug と同じ考え方(ASCII 以外は区切りに寄せる)
    function slugify(text) {
        var s = (text || '').toLowerCase().trim();
        var out = '';
        for (var i = 0; i < s.length; i++) {
            var c = s[i];
            if (/[a-z0-9]/.test(c)) { out += c; }
            else { out += '-'; }
        }
        out = out.replace(/-{2,}/g, '-').replace(/^-+|-+$/g, '');
        return out || 'section';
    }
})();
