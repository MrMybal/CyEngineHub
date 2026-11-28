/* Paste into the console of https://www.fab.com while signed in. No dependencies. */
(() => {
    "use strict";
    const ORIGIN = "https://www.fab.com";
    const SELLER = "Quixel Megascans";
    const SELLER_UID = "45ea3429-f62c-4f17-aa15-5bb9dfcd0079";
    const UUID = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
    const fail = message => { throw new Error(message); };
    const isQuixel = item => item?.user?.uid === SELLER_UID && item.user.sellerName === SELLER;
    const validId = id => typeof id === "string" && UUID.test(id);

    function partitions(aggregation, taxonomy) {
        const root = aggregation?.aggregations?.categoryPerListingType;
        if (!root?.buckets || root.othersCount !== 0) fail("Décompte du catalogue incomplet ou format Fab modifié.");
        const result = [];
        let total = 0;
        function flatten(nodes, byId) {
            for (const node of nodes) {
                byId.set(node.uid, node.slug);
                flatten(node.children || [], byId);
            }
        }
        for (const [type, bucket] of Object.entries(root.buckets)) {
            const categories = bucket.category;
            if (!Number.isSafeInteger(bucket.docCount) || bucket.docCount < 0 ||
                !categories?.buckets || categories.othersCount !== 0) fail("Catégories incomplètes.");
            const byId = new Map();
            flatten(taxonomy?.results?.[type] || [], byId);
            let count = 0;
            for (const [id, category] of Object.entries(categories.buckets)) {
                const slug = byId.get(id);
                if (!slug || !Number.isSafeInteger(category.docCount) || category.docCount <= 0 ||
                    category.docCount >= 9000) fail("Catégorie inconnue ou trop grande : adaptation du script nécessaire.");
                count += category.docCount;
            }
            if (count !== bucket.docCount) fail("Le décompte des catégories ne couvre pas tout le catalogue.");
            // A category filter includes its descendants. Query disjoint roots, never
            // each assigned category separately, or parents would overlap children.
            let covered = 0;
            function descendants(node) { return [node.uid, ...(node.children || []).flatMap(descendants)]; }
            for (const node of taxonomy.results[type] || []) {
                const ids = descendants(node);
                const groupCount = ids.reduce((n, id) => n + (categories.buckets[id]?.docCount || 0), 0);
                if (!groupCount) continue;
                if (groupCount >= 9000) fail("Catégorie trop grande : adaptation du script nécessaire.");
                covered += groupCount;
                result.push({ type, ids, slug: node.slug, count: groupCount });
            }
            if (covered !== count) fail("Les catégories ne forment pas un partitionnement complet.");
            total += count;
        }
        if (!total) fail("Catalogue vide : aucun ajout lancé.");
        return { total, groups: result };
    }

    function freeOffer(listing, prices, id) {
        if (listing?.uid !== id || !isQuixel(listing)) fail("Identité du produit ou du vendeur inattendue.");
        if (!Array.isArray(listing.licenses) || !Array.isArray(prices?.offers)) fail("Format des prix Fab modifié.");
        // Require a zero base price in both responses; never infer free from a missing amount.
        for (const slug of ["professional", "personal"]) {
            const license = listing.licenses.find(l => l.slug === slug && l.group === "standard" &&
                typeof l.offerId === "string" && /^[0-9a-f]{32}$/i.test(l.offerId) && l.priceTier?.price === 0);
            if (!license) continue;
            const offer = prices.offers.find(o => o.offerId === license.offerId);
            if (offer?.price === 0 && (offer.discountedPrice === null || offer.discountedPrice === 0) &&
                (offer.vat === undefined || offer.vat === null || offer.vat === 0) &&
                typeof offer.currencyCode === "string" && offer.currencyCode === license.priceTier.currencyCode) return license.offerId;
        }
        return null;
    }

    function pageCursor(page, seen) {
        if (!Array.isArray(page?.results) || !page.cursors || !("next" in page.cursors)) fail("Pagination Fab inconnue.");
        const next = page.cursors.next;
        if (next === null) return null;
        if (typeof next !== "string" || !next || seen.has(next) || !page.results.length) fail("Pagination interrompue ou répétée.");
        seen.add(next);
        return next;
    }

    function requestPath(path, method) {
        const url = new URL(path, ORIGIN);
        if (url.origin !== ORIGIN || url.username || url.password || url.hash) fail("URL Fab refusée.");
        const id = "[0-9a-f-]{36}";
        const allowed = method === "POST"
            ? new RegExp(`^/i/listings/${id}/add-to-library$`, "i").test(url.pathname) && !url.search
            : method === "GET" && (/^\/i\/(?:users\/me|csrf|taxonomy\/categories\/tree|listings\/search|library\/search)$/.test(url.pathname) ||
                new RegExp(`^/i/(?:listings/${id}(?:/prices-infos)?|users/me/listings-states/${id})$`, "i").test(url.pathname));
        if (!allowed) fail("Route Fab refusée.");
        return url.href;
    }

    function createRunner(env) {
        let running = false;
        let controller;
        let report = {};
        const log = text => env.log(`[Megascans] ${text}`);
        const check = () => { if (controller.signal.aborted) throw new Error("Arrêt demandé. Les ajouts confirmés sont conservés."); };

        async function request(path, { method = "GET", body } = {}) {
            const url = requestPath(path, method);
            for (let attempt = 0; attempt < 4; attempt++) {
                check();
                await env.sleep(report.delayMs, controller.signal);
                const headers = { Accept: "application/json" };
                if (method === "POST") {
                    const csrf = env.csrf();
                    if (!csrf) fail("Jeton CSRF absent : recharge Fab et reconnecte-toi.");
                    headers["X-CsrfToken"] = csrf;
                }
                const timeout = new AbortController();
                const timer = setTimeout(() => timeout.abort(), 30000);
                const abort = () => timeout.abort();
                controller.signal.addEventListener("abort", abort, { once: true });
                let response;
                try {
                    response = await env.fetch(url, { method, headers, body, credentials: "same-origin",
                        mode: "same-origin", redirect: "error", cache: "no-store", signal: timeout.signal });
                    if (response.redirected) fail("Redirection Fab : reconnecte-toi dans le site.");
                    if (response.status === 429 && method === "GET" && attempt < 3) {
                        const retry = response.headers.get("Retry-After");
                        const requestedMs = /^\d+$/.test(retry ?? "") ? Number(retry) * 1000 : Date.parse(retry ?? "") - Date.now();
                        const delay = Math.max(30000 * (attempt + 1), Number.isNaN(requestedMs) ? 0 : requestedMs);
                        if (delay > 2147483647) fail("Délai de reprise Fab trop long pour cet onglet. Relance après le délai indiqué par Fab.");
                        log(`Limite Fab : attente de ${Math.ceil(delay / 1000)} s.`);
                        await env.sleep(delay, controller.signal);
                        continue;
                    }
                    if (response.status >= 500 && method === "GET" && attempt < 3) {
                        await env.sleep(2000 * 2 ** attempt, controller.signal);
                        continue;
                    }
                    if (!response.ok) fail(`Fab HTTP ${response.status}. Arrêt ; vérifie la connexion, la licence ou la fiche sur Fab, puis relance. Aucun POST n'est réessayé automatiquement.`);
                    if (response.status === 204) return null;
                    if (!(response.headers.get("Content-Type") || "").includes("application/json")) fail("Fab renvoie une page de connexion ou de vérification. Termine-la sur le site.");
                    return await response.json();
                } finally {
                    clearTimeout(timer);
                    controller.signal.removeEventListener("abort", abort);
                }
            }
        }

        async function account(expected) {
            const me = await request("/i/users/me");
            if (!me || me.isAnonymous !== false || typeof me.uid !== "string" || !me.uid) fail("Connecte-toi à Fab dans cet onglet.");
            if (expected && me.uid !== expected) fail("Le compte Fab a changé : arrêt avant le prochain ajout.");
            return me.uid;
        }

        async function ownedLibrary() {
            const owned = new Set();
            const cursors = new Set();
            let cursor = null;
            do {
                const query = new URLSearchParams({ source: "acquired", sort_by: "-createdAt" });
                if (cursor) query.set("cursor", cursor);
                const page = await request(`/i/library/search?${query}`);
                cursor = pageCursor(page, cursors);
                for (const item of page.results) {
                    // A Claim All entitlement alone does not prove presence in My Library.
                    if (item.source === "acquired" && item.entitlement && validId(item.listing?.uid)) owned.add(item.listing.uid);
                }
                log(`Bibliothèque : ${owned.size} fiches acquises lues.`);
            } while (cursor);
            return owned;
        }

        async function execute(options) {
            const uid = await account();
            const work = async () => {
                const key = `cy.megascans.library.v1:${uid}`;
                let saved;
                try { saved = JSON.parse(env.storage.getItem(key) || '{"version":1,"done":[]}'); }
                catch { fail("Sauvegarde locale illisible. Ne la supprime pas sans conserver une copie."); }
                if (saved.version !== 1 || !Array.isArray(saved.done) || !saved.done.every(validId)) fail("Sauvegarde locale incompatible.");
                const done = new Set(saved.done);
                function save() { env.storage.setItem(key, JSON.stringify({ version: 1, done: [...done], updatedAt: new Date().toISOString() })); }
                // Verify storage before any mutation; only confirmed IDs are persisted.
                if (!options.dryRun) save();
                const known = await ownedLibrary();
                const census = await request(`/i/listings/search?${new URLSearchParams({ seller: SELLER, sort_by: "listingTypeWeight", aggregate_on: "category_per_listing_type" })}`);
                const taxonomy = await request("/i/taxonomy/categories/tree");
                const plan = partitions(census, taxonomy);
                report.total = plan.total;
                log(`${plan.total} assets annoncés ; ${plan.groups.length} catégories. Mode ${options.dryRun ? "LECTURE SEULE" : "AJOUT GRATUIT"}.`);
                if (!options.dryRun && !env.csrf()) await request("/i/csrf");
                const seen = new Set();
                for (const group of plan.groups) {
                    const groupSeen = new Set();
                    const cursors = new Set();
                    let cursor = null;
                    do {
                        await account(uid);
                        const query = new URLSearchParams({ seller: SELLER, sort_by: "listingTypeWeight", listing_types: group.type, categories: group.slug });
                        if (cursor) query.set("cursor", cursor);
                        const page = await request(`/i/listings/search?${query}`);
                        cursor = pageCursor(page, cursors);
                        for (const item of page.results) {
                            check();
                            if (!validId(item?.uid) || !isQuixel(item) || item.listingType !== group.type || !group.ids.includes(item.category?.uid)) fail("Le filtre Fab ne correspond plus à la catégorie attendue.");
                            groupSeen.add(item.uid);
                            if (seen.has(item.uid)) continue;
                            seen.add(item.uid);
                            report.seen = seen.size;
                            if (known.has(item.uid) || done.has(item.uid)) { report.owned++; continue; }
                            report.current = `${ORIGIN}/listings/${item.uid}`;
                            if (options.dryRun) {
                                report.candidates++;
                            } else {
                                const listing = await request(`/i/listings/${item.uid}`);
                                const prices = await request(`/i/listings/${item.uid}/prices-infos`);
                                const offer = freeOffer(listing, prices, item.uid);
                                if (!offer) {
                                    report.excluded++;
                                    report.exclusions.push({ id: item.uid, title: item.title, reason: "Prix nul non confirmé" });
                                    continue;
                                }
                                await account(uid);
                                const body = new FormData();
                                body.append("offer_id", offer);
                                await request(`/i/listings/${item.uid}/add-to-library`, { method: "POST", body });
                                const state = await request(`/i/users/me/listings-states/${item.uid}`);
                                if (state?.acquired !== true) fail("Ajout non confirmé par Fab. Relance après vérification de la fiche.");
                                done.add(item.uid);
                                save();
                                report.added++;
                                known.add(item.uid);
                            }
                            if (report.added + report.candidates >= options.limit) {
                                log("Limite de cet essai atteinte. Le catalogue n'a pas été parcouru entièrement.");
                                return;
                            }
                        }
                        log(`${report.seen}/${report.total} parcourus · ${report.added} ajoutés · ${report.owned} déjà présents · ${report.excluded} exclus · ${report.candidates} candidats non vérifiés.`);
                    } while (cursor);
                    if (groupSeen.size !== group.count) fail("Catalogue modifié ou pagination tronquée : le décompte de catégorie diffère. Relance pour compléter.");
                }
                if (seen.size !== plan.total) fail("Le décompte final diffère du catalogue annoncé. Relance pour compléter.");
                report.fullCatalogue = true;
                log(options.dryRun ? "Analyse complète ; aucun ajout. Le prix de chaque candidat sera vérifié au moment de l'ajout." : "Parcours complet. Consulte les exclusions éventuelles avec fabMegascans.report().");
            };
            if (env.lock) return env.lock(`cy.megascans.library:${uid}`, async lock => {
                if (!lock) fail("Un traitement est déjà actif dans un autre onglet Fab.");
                return work();
            });
            if (!options.dryRun) fail("Verrou entre onglets indisponible : utilise une version récente de Chrome, Edge ou Firefox.");
            return work();
        }

        return {
            async run({ dryRun = true, limit = Infinity, delayMs = 500 } = {}) {
                if (running) fail("Un traitement est déjà actif dans cet onglet.");
                if (typeof dryRun !== "boolean" || !(limit === Infinity || Number.isSafeInteger(limit) && limit > 0) ||
                    !Number.isFinite(delayMs) || delayMs < 500) fail("Options invalides : dryRun booléen, limit entier positif, delayMs >= 500.");
                running = true;
                controller = new AbortController();
                report = { dryRun, delayMs, total: 0, seen: 0, added: 0, owned: 0, excluded: 0, candidates: 0, exclusions: [], fullCatalogue: false };
                try { await execute({ dryRun, limit }); }
                catch (error) { report.error = error.message; log(error.message); }
                finally { running = false; report.finishedAt = new Date().toISOString(); }
                return structuredClone(report);
            },
            stop() { controller?.abort(); },
            report() { return structuredClone(report); },
            get running() { return running; }
        };
    }

    if (typeof module === "object" && module.exports) {
        module.exports = { partitions, freeOffer, pageCursor, requestPath, createRunner };
        return;
    }
    if (location.origin !== ORIGIN || window.top !== window) fail("Ouvre https://www.fab.com dans l'onglet principal.");
    if (window.fabMegascans?.running) fail("Le script est déjà en cours.");
    window.fabMegascans = createRunner({
        fetch: window.fetch.bind(window), storage: window.localStorage, log: console.log.bind(console),
        csrf: () => document.cookie.split(";").map(c => c.trim()).find(c => c.startsWith("fab_csrftoken="))?.slice("fab_csrftoken=".length),
        lock: navigator.locks ? (name, action) => navigator.locks.request(name, { ifAvailable: true }, action) : null,
        sleep: (ms, signal) => new Promise((resolve, reject) => {
            if (signal.aborted) { reject(new Error("Arrêt demandé.")); return; }
            const abort = () => { clearTimeout(timer); reject(new Error("Arrêt demandé.")); };
            const timer = setTimeout(() => { signal.removeEventListener("abort", abort); resolve(); }, ms);
            signal.addEventListener("abort", abort, { once: true });
        })
    });
    console.log("Megascans prêt. Aucun ajout effectué.\nEssai sans ajout : await fabMegascans.run({ limit: 5 })\nEssai de 5 ajouts : await fabMegascans.run({ dryRun: false, limit: 5 })\nTout ajouter : await fabMegascans.run({ dryRun: false })\nArrêter : fabMegascans.stop()\nBilan : fabMegascans.report()");
})();
