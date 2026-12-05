/*
 * FreePdf viewer for <pdf-viewer> (FreePdf.AspNetCore). No dependencies.
 * Reads {src}/info for the page sizes and loads {src}/page/{n}?dpi=... images as pages scroll into view.
 * Each viewer element raises "freepdf:load" (detail: { pageCount }) and "freepdf:pagechange" (detail: { page }, 0-based).
 * Script use: FreePdfViewer.init(element) returns { goTo(page), next(), previous(), setZoom(zoomOrMode), page, pageCount }.
 */
(function () {
    'use strict';
    if (window.FreePdfViewer) { return; }

    var ZOOMS = [0.25, 0.5, 0.75, 1, 1.25, 1.5, 2, 3, 4];
    var GAP = 12;

    function el(tag, className, text) {
        var e = document.createElement(tag);
        if (className) { e.className = className; }
        if (text !== undefined) { e.textContent = text; }
        return e;
    }

    function button(label, title, onClick) {
        var b = el('button', 'freepdf-viewer__button', label);
        b.type = 'button';
        b.title = title;
        b.setAttribute('aria-label', title);
        b.addEventListener('click', onClick);
        return b;
    }

    function Viewer(root) {
        this.root = root;
        this.src = (root.getAttribute('data-src') || '').replace(/\/+$/, '');
        this.mode = root.getAttribute('data-mode') === 'single' ? 'single' : 'continuous';
        this.zoomSetting = root.getAttribute('data-zoom') || 'fit-width';
        this.maxDpi = parseFloat(root.getAttribute('data-max-dpi')) || 300;
        this.format = root.getAttribute('data-format') || '';
        this.page = Math.max(0, parseInt(root.getAttribute('data-page'), 10) || 0);
        this.pages = [];
        this.zoom = 1;
        this.boxes = [];
        this.build(root.getAttribute('data-toolbar') !== 'false', root.getAttribute('data-download'));
        this.load();
    }

    Viewer.prototype.build = function (toolbar, download) {
        var self = this;
        var root = this.root;
        root.textContent = '';
        if (toolbar) {
            var bar = el('div', 'freepdf-viewer__toolbar');
            bar.setAttribute('role', 'toolbar');
            this.prevButton = button('‹', 'Previous page', function () { self.goTo(self.page - 1); });
            this.pageInput = el('input', 'freepdf-viewer__page-number');
            this.pageInput.type = 'number';
            this.pageInput.min = '1';
            this.pageInput.setAttribute('aria-label', 'Page number');
            this.pageInput.addEventListener('change', function () { self.goTo((parseInt(self.pageInput.value, 10) || 1) - 1); });
            this.countLabel = el('span', 'freepdf-viewer__count', '/ –');
            this.nextButton = button('›', 'Next page', function () { self.goTo(self.page + 1); });
            this.zoomSelect = el('select', 'freepdf-viewer__zoom');
            this.zoomSelect.setAttribute('aria-label', 'Zoom');
            [['fit-width', 'Fit width'], ['fit-page', 'Fit page']].concat(ZOOMS.map(function (z) { return [String(z), Math.round(z * 100) + '%']; }))
                .forEach(function (o) { var opt = el('option', null, o[1]); opt.value = o[0]; self.zoomSelect.appendChild(opt); });
            this.customZoom = el('option', null, '');
            this.customZoom.value = 'custom';
            this.customZoom.hidden = true;
            this.zoomSelect.appendChild(this.customZoom);
            this.zoomSelect.addEventListener('change', function () { self.setZoom(self.zoomSelect.value); });
            var zoomOut = button('−', 'Zoom out', function () { self.step(-1); });
            var zoomIn = button('+', 'Zoom in', function () { self.step(1); });
            var modeButton = button(this.mode === 'single' ? 'Continuous' : 'Single page', 'Switch between all pages and one page at a time', function () {
                self.mode = self.mode === 'single' ? 'continuous' : 'single';
                modeButton.textContent = self.mode === 'single' ? 'Continuous' : 'Single page';
                var page = self.page;
                self.layout();
                self.goTo(page);
            });
            [this.prevButton, this.pageInput, this.countLabel, this.nextButton, el('span', 'freepdf-viewer__sep'), zoomOut, this.zoomSelect, zoomIn,
                el('span', 'freepdf-viewer__sep'), modeButton].forEach(function (c) { bar.appendChild(c); });
            if (download) {
                var link = el('a', 'freepdf-viewer__button freepdf-viewer__download', 'Download');
                link.href = download;
                link.setAttribute('download', '');
                bar.appendChild(link);
            }
            root.appendChild(bar);
        }

        this.scroller = el('div', 'freepdf-viewer__pages');
        this.scroller.tabIndex = 0;
        this.scroller.setAttribute('aria-label', 'Pages');
        this.scroller.addEventListener('scroll', function () { self.onScroll(); }, { passive: true });
        this.scroller.addEventListener('keydown', function (e) {
            if (e.key === 'ArrowRight' || (self.mode === 'single' && e.key === 'PageDown')) { self.goTo(self.page + 1); e.preventDefault(); }
            else if (e.key === 'ArrowLeft' || (self.mode === 'single' && e.key === 'PageUp')) { self.goTo(self.page - 1); e.preventDefault(); }
        });
        root.appendChild(this.scroller);

        if ('IntersectionObserver' in window) {
            this.observer = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) { if (entry.isIntersecting) { self.show(entry.target); } });
            }, { root: this.scroller, rootMargin: '100% 0px' });
        }

        if ('ResizeObserver' in window) {
            var width = 0, height = 0;
            new ResizeObserver(function () {
                var w = self.scroller.clientWidth, h = self.scroller.clientHeight;
                if (self.pages.length && self.zoomSetting.indexOf('fit') === 0 && (Math.abs(w - width) > 1 || Math.abs(h - height) > 1)) {
                    self.relayoutKeepingPlace();
                }
                width = w; height = h;
            }).observe(this.scroller);
        }
    };

    Viewer.prototype.load = function () {
        var self = this;
        fetch(this.src + '/info', { credentials: 'same-origin' })
            .then(function (r) { if (!r.ok) { throw new Error(r.status === 404 ? 'The document was not found.' : 'The document could not be opened (' + r.status + ').'); } return r.json(); })
            .then(function (info) {
                self.pages = info.pages;
                self.page = Math.min(self.page, self.pages.length - 1);
                if (self.countLabel) { self.countLabel.textContent = '/ ' + self.pages.length; self.pageInput.max = String(self.pages.length); }
                self.layout();
                self.goTo(self.page);
                self.root.dispatchEvent(new CustomEvent('freepdf:load', { detail: { pageCount: self.pages.length, metadata: info.metadata } }));
            })
            .catch(function (e) {
                self.scroller.textContent = '';
                var message = el('div', 'freepdf-viewer__error', e.message);
                message.setAttribute('role', 'alert');
                self.scroller.appendChild(message);
            });
    };

    Viewer.prototype.cssPerPoint = function () { return 96 / 72; };

    Viewer.prototype.computeZoom = function () {
        var s = this.zoomSetting;
        if (s !== 'fit-width' && s !== 'fit-page') { return Math.min(8, Math.max(0.1, parseFloat(s) || 1)); }
        var widest = 0;
        this.pages.forEach(function (p) { widest = Math.max(widest, p.width); });
        var page = this.pages[this.page] || this.pages[0];
        var width = this.scroller.clientWidth - 2 * GAP;
        var byWidth = width / ((s === 'fit-width' ? widest : page.width) * this.cssPerPoint());
        if (s === 'fit-width') { return Math.max(0.1, byWidth); }
        var byHeight = (this.scroller.clientHeight - 2 * GAP) / (page.height * this.cssPerPoint());
        return Math.max(0.1, Math.min(byWidth, byHeight));
    };

    /** Builds one box per page at the current zoom; images load as boxes come into view. */
    Viewer.prototype.layout = function () {
        var self = this;
        this.zoom = this.computeZoom();
        if (this.observer) { this.observer.disconnect(); }
        this.scroller.textContent = '';
        this.boxes = this.pages.map(function (p, i) {
            var box = el('div', 'freepdf-viewer__page');
            box.style.width = Math.round(p.width * self.cssPerPoint() * self.zoom) + 'px';
            box.style.height = Math.round(p.height * self.cssPerPoint() * self.zoom) + 'px';
            box.setAttribute('data-index', String(i));
            box.hidden = self.mode === 'single' && i !== self.page;
            self.scroller.appendChild(box);
            if (self.observer) { self.observer.observe(box); } else { self.show(box); }
            return box;
        });
        this.updateToolbar();
    };

    /** Loads (or reloads, sharper) the image for a page box at the resolution it is shown at. */
    Viewer.prototype.show = function (box) {
        var dpi = Math.min(this.maxDpi, Math.ceil(96 * this.zoom * (window.devicePixelRatio || 1) / 24) * 24);
        if (box.getAttribute('data-dpi') === String(dpi)) { return; }
        var index = parseInt(box.getAttribute('data-index'), 10);
        var img = box.firstChild || box.appendChild(el('img'));
        img.alt = 'Page ' + (index + 1);
        img.decoding = 'async';
        img.src = this.src + '/page/' + index + '?dpi=' + dpi + (this.format ? '&format=' + encodeURIComponent(this.format) : '');
        box.setAttribute('data-dpi', String(dpi));
    };

    Viewer.prototype.onScroll = function () {
        if (this.mode === 'single' || !this.boxes.length) { return; }
        var probe = this.scroller.scrollTop + this.scroller.clientHeight / 4;
        var page = this.boxes.length - 1;
        for (var i = 0; i < this.boxes.length; i++) {
            if (probe < this.boxes[i].offsetTop + this.boxes[i].offsetHeight) { page = i; break; }
        }
        this.setPage(page);
    };

    Viewer.prototype.setPage = function (page) {
        if (page === this.page) { return; }
        this.page = page;
        this.updateToolbar();
        this.root.dispatchEvent(new CustomEvent('freepdf:pagechange', { detail: { page: page } }));
    };

    Viewer.prototype.goTo = function (page) {
        if (!this.pages.length) { return; }
        page = Math.max(0, Math.min(this.pages.length - 1, page | 0));
        var changed = page !== this.page;
        if (this.mode === 'single') {
            var previous = this.boxes[this.page];
            if (previous) { previous.hidden = true; }
            this.boxes[page].hidden = false;
            if (this.zoomSetting === 'fit-page' && page !== this.page) {
                this.page = page;
                this.layout(); // each page is fitted on its own, so a landscape page fills the view too
            }
            this.scroller.scrollTop = 0;
            if (!this.observer) { this.show(this.boxes[page]); }
        } else {
            this.scroller.scrollTop = this.boxes[page].offsetTop - GAP;
        }
        this.page = page;
        this.updateToolbar();
        if (changed) { this.root.dispatchEvent(new CustomEvent('freepdf:pagechange', { detail: { page: page } })); }
    };

    Viewer.prototype.next = function () { this.goTo(this.page + 1); };

    Viewer.prototype.previous = function () { this.goTo(this.page - 1); };

    /** Sets the zoom: a number (1 = printed size), "fit-width" or "fit-page". */
    Viewer.prototype.setZoom = function (zoom) {
        this.zoomSetting = String(zoom);
        this.relayoutKeepingPlace();
    };

    Viewer.prototype.step = function (direction) {
        var current = this.zoom;
        var next = direction > 0
            ? ZOOMS.filter(function (z) { return z > current + 0.001; })[0] || 4
            : ZOOMS.filter(function (z) { return z < current - 0.001; }).pop() || 0.25;
        this.setZoom(next);
    };

    Viewer.prototype.relayoutKeepingPlace = function () {
        var box = this.boxes[this.page];
        var fraction = box && box.offsetHeight ? (this.scroller.scrollTop - box.offsetTop) / box.offsetHeight : 0;
        this.layout();
        box = this.boxes[this.page];
        if (box && this.mode !== 'single') { this.scroller.scrollTop = box.offsetTop + fraction * box.offsetHeight; }
    };

    Viewer.prototype.updateToolbar = function () {
        if (!this.pageInput) { return; }
        this.pageInput.value = String(this.page + 1);
        this.prevButton.disabled = this.page <= 0;
        this.nextButton.disabled = this.page >= this.pages.length - 1;
        var fixed = this.zoomSetting === 'fit-width' || this.zoomSetting === 'fit-page' || ZOOMS.indexOf(parseFloat(this.zoomSetting)) >= 0;
        this.customZoom.hidden = fixed;
        this.customZoom.textContent = Math.round(this.zoom * 100) + '%';
        this.zoomSelect.value = fixed ? (this.zoomSetting.indexOf('fit') === 0 ? this.zoomSetting : String(parseFloat(this.zoomSetting))) : 'custom';
    };

    function init(root) {
        if (!root.freePdf) {
            var viewer = new Viewer(root);
            root.freePdf = {
                goTo: function (p) { viewer.goTo(p); },
                next: function () { viewer.next(); },
                previous: function () { viewer.previous(); },
                setZoom: function (z) { viewer.setZoom(z); },
                get page() { return viewer.page; },
                get pageCount() { return viewer.pages.length; }
            };
        }
        return root.freePdf;
    }

    function initAll(scope) {
        Array.prototype.forEach.call((scope || document).querySelectorAll('[data-freepdf-viewer]'), init);
    }

    window.FreePdfViewer = { init: init, initAll: initAll };
    if (document.readyState === 'loading') { document.addEventListener('DOMContentLoaded', function () { initAll(); }); } else { initAll(); }

    // Viewers added later (partial page updates, htmx, Blazor enhanced navigation) start by themselves.
    if ('MutationObserver' in window) {
        new MutationObserver(function (changes) {
            changes.forEach(function (c) {
                Array.prototype.forEach.call(c.addedNodes, function (n) {
                    if (n.nodeType !== 1) { return; }
                    if (n.hasAttribute('data-freepdf-viewer')) { init(n); }
                    initAll(n);
                });
            });
        }).observe(document.documentElement, { childList: true, subtree: true });
    }
})();
