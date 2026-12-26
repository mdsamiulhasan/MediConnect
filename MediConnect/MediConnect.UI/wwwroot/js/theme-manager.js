/**
 * MediConnect Theme Manager (centralized)
 * Supports two appearance modes: light ("Clean Medical Light") and dark ("Midnight Medical Dark").
 * - Persists in localStorage (mediconnect.* keys)
 * - Applies without reload, no flash (early apply in layout head)
 * - Works with dynamically loaded content (attribute-driven + delegated handlers)
 */
(function (window, document) {
    'use strict';

    var STORAGE_MODE = 'mediconnect.theme.mode';
    var STORAGE_COLOR = 'mediconnect.theme.color';
    var DEFAULT_MODE = 'light';
    var DEFAULT_COLOR = 'blue';
    var VALID_MODES = { light: true, dark: true, blue: true };
    var VALID_COLORS = {
        blue: true, green: true, purple: true, red: true, orange: true,
        cyan: true, teal: true, pink: true, indigo: true, amber: true, slate: true
    };

    function normalizeMode(mode) {
        return VALID_MODES[mode] ? mode : DEFAULT_MODE;
    }

    function normalizeColor(color) {
        return VALID_COLORS[color] ? color : DEFAULT_COLOR;
    }

    function readSetting(key, fallback) {
        try {
            var value = window.localStorage.getItem(key);
            return value ? value : fallback;
        } catch (e) { return fallback; }
    }

    function writeSetting(key, value) {
        try { window.localStorage.setItem(key, value); } catch (e) { /* ignore */ }
    }

    function applyToRoot(mode, color) {
        var root = document.documentElement;
        var m = normalizeMode(mode);
        var c = normalizeColor(color);
        root.setAttribute('data-theme', m);
        root.setAttribute('data-color', c);
        root.style.colorScheme = (m === 'dark') ? 'dark' : 'light';
    }

    function syncControls(settings) {
        var modeInputs = document.querySelectorAll('[data-theme-mode-option]');
        for (var i = 0; i < modeInputs.length; i++) {
            var input = modeInputs[i];
            var isMatch = normalizeMode(input.getAttribute('data-theme-mode-option')) === settings.mode;
            if (input.type === 'radio' || input.type === 'checkbox') input.checked = isMatch;
            input.setAttribute('aria-pressed', isMatch ? 'true' : 'false');
            input.classList.toggle('is-active', isMatch);
            input.classList.toggle('active', isMatch);
        }

        var colorButtons = document.querySelectorAll('[data-theme-color-option]');
        for (var j = 0; j < colorButtons.length; j++) {
            var btn = colorButtons[j];
            var isColor = btn.getAttribute('data-theme-color-option') === settings.color;
            btn.classList.toggle('is-active', isColor);
            btn.classList.toggle('active', isColor);
            btn.setAttribute('aria-pressed', isColor ? 'true' : 'false');
        }

        var modeNames = { light: 'Clean Medical Light', dark: 'Midnight Medical Dark', blue: 'Ocean Medical Blue' };
        var labels = document.querySelectorAll('[data-theme-current-label]');
        for (var k = 0; k < labels.length; k++) {
            labels[k].textContent = (modeNames[settings.mode] || settings.mode);
        }
    }

    function notify(settings) {
        try { document.dispatchEvent(new CustomEvent('mediconnect:themechange', { detail: settings })); } catch (e) { }
    }

    var ThemeManager = {
        init: function () {
            var settings = this.getSettings();
            applyToRoot(settings.mode, settings.color);
            syncControls(settings);
            this._bindOnce();
            return settings;
        },

        // Requested API
        setTheme: function (theme) { return this.setMode(theme); },
        getCurrentTheme: function () { return this.getSettings().mode; },
        toggleTheme: function () {
            var mode = this.getSettings().mode;
            return this.setMode(mode === 'dark' ? 'light' : 'dark');
        },
        resetTheme: function () { return this.reset(); },

        // Backward-compatible API
        setMode: function (mode) {
            var nextMode = normalizeMode(mode);
            var settings = this.getSettings();
            settings.mode = nextMode;
            writeSetting(STORAGE_MODE, nextMode);
            applyToRoot(settings.mode, settings.color);
            syncControls(settings);
            notify(settings);
            return settings;
        },
        setColor: function (color) {
            var nextColor = normalizeColor(color);
            var settings = this.getSettings();
            settings.color = nextColor;
            writeSetting(STORAGE_COLOR, nextColor);
            applyToRoot(settings.mode, settings.color);
            syncControls(settings);
            notify(settings);
            return settings;
        },
        getSettings: function () {
            return {
                mode: normalizeMode(readSetting(STORAGE_MODE, DEFAULT_MODE)),
                color: normalizeColor(readSetting(STORAGE_COLOR, DEFAULT_COLOR))
            };
        },
        reset: function () {
            writeSetting(STORAGE_MODE, DEFAULT_MODE);
            writeSetting(STORAGE_COLOR, DEFAULT_COLOR);
            applyToRoot(DEFAULT_MODE, DEFAULT_COLOR);
            var settings = this.getSettings();
            syncControls(settings);
            notify(settings);
            return settings;
        },

        _bound: false,
        _bindOnce: function () {
            if (this._bound) { syncControls(this.getSettings()); return; }
            this._bound = true;

            document.addEventListener('click', function (event) {
                var target = event.target;
                if (!target || !target.closest) return;

                var resetBtn = target.closest('[data-theme-reset]');
                if (resetBtn) { event.preventDefault(); ThemeManager.reset(); return; }

                var modeBtn = target.closest('[data-theme-mode-option]');
                if (modeBtn) {
                    var mode = modeBtn.getAttribute('data-theme-mode-option');
                    if (mode) {
                        if (modeBtn.tagName !== 'INPUT') event.preventDefault();
                        ThemeManager.setMode(mode);
                    }
                    return;
                }

                var colorBtn = target.closest('[data-theme-color-option]');
                if (colorBtn) {
                    var color = colorBtn.getAttribute('data-theme-color-option');
                    if (color) { event.preventDefault(); ThemeManager.setColor(color); }
                }
            });

            document.addEventListener('change', function (event) {
                var target = event.target;
                if (!target || !target.getAttribute) return;
                var mode = target.getAttribute('data-theme-mode-option');
                if (mode && target.tagName === 'INPUT') {
                    if (target.type === 'checkbox') ThemeManager.setMode(target.checked ? 'dark' : 'light');
                    else if (target.checked) ThemeManager.setMode(mode);
                }
            });
        }
    };

    window.MediConnectThemeManager = ThemeManager;
    window.ThemeManager = ThemeManager; // alias requested by spec
    window.MediConnectThemeManager.__applyEarly = function () {
        applyToRoot(readSetting(STORAGE_MODE, DEFAULT_MODE), readSetting(STORAGE_COLOR, DEFAULT_COLOR));
    };
})(window, document);
