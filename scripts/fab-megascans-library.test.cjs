"use strict";
const { test } = require("node:test");
const assert = require("node:assert/strict");
const { partitions, freeOffer, pageCursor, requestPath, createRunner } = require("./fab-megascans-library.js");

const ID = "854ffc09-e07f-45c2-9569-37cb7c4ab9c2";
const ID2 = "854ffc09-e07f-45c2-9569-37cb7c4ab9c3";
const CATEGORY = "dcacfa12-657d-466f-96d0-abde253a9bf2";
const OFFER = "134da93aa1134523a9c9670fc8fcf295";
const user = { uid: "45ea3429-f62c-4f17-aa15-5bb9dfcd0079", sellerName: "Quixel Megascans" };
const listing = id => ({ uid: id, user, title: "Test asset", listingType: "material", category: { uid: CATEGORY },
    isFree: false, licenses: [{ group: "standard", slug: "professional", offerId: OFFER,
        priceTier: { price: 0, currencyCode: "EUR" } }] });
const prices = () => ({ offers: [{ offerId: OFFER, price: 0, discountedPrice: 0, vat: 0, currencyCode: "EUR" }] });
const census = count => ({ aggregations: { categoryPerListingType: { othersCount: 0, buckets: {
    material: { docCount: count, category: { othersCount: 0, buckets: { [CATEGORY]: { docCount: count } } } }
} } } });
const taxonomy = { results: { material: [{ uid: CATEGORY, slug: "nature-terrain--vegetation", children: [] }] } };
const page = (results, next = null) => ({ results, cursors: { next } });

function fixture({ ids = [ID], library = [], changeAccount = false, status = 200, confirm = true, paid = false, storageFailure = false, invalidJson = false } = {}) {
    const calls = [];
    const stored = new Map();
    let accounts = 0;
    const runner = createRunner({
        fetch: async (url, options) => {
            const path = new URL(url).pathname;
            calls.push({ path, method: options.method, options });
            let data;
            let code = 200;
            if (path === "/i/users/me") data = { uid: changeAccount && ++accounts > 2 ? "other-account" : "test-account", isAnonymous: false };
            else if (path === "/i/library/search") data = page(library);
            else if (path === "/i/taxonomy/categories/tree") data = taxonomy;
            else if (path === "/i/listings/search") data = new URL(url).searchParams.has("aggregate_on") ? census(ids.length) : page(ids.map(listing));
            else if (path.endsWith("/add-to-library")) { code = status; data = {}; }
            else if (path.includes("/listings-states/")) data = { uid: path.split("/").at(-1), acquired: confirm };
            else if (path.endsWith("/prices-infos")) {
                data = prices();
                if (paid) data.offers[0].price = 4.99;
            }
            else data = listing(path.split("/").at(-1));
            return { ok: code >= 200 && code < 300, status: code, redirected: false,
                headers: new Headers({ "Content-Type": invalidJson ? "text/html" : "application/json" }), json: async () => data };
        },
        storage: { getItem: key => stored.get(key) ?? null, setItem: (key, value) => { if (storageFailure) throw new Error("quota"); stored.set(key, value); } },
        csrf: () => "test-csrf", log: () => {}, sleep: async () => {},
        lock: async (_name, action) => action({ name: "test-lock" })
    });
    return { runner, calls, stored, posts: () => calls.filter(c => c.method === "POST") };
}

test("current public Fab prices are free even when search isFree is false", () => {
    assert.equal(freeOffer(listing(ID), prices(), ID), OFFER);
});

test("paid, missing, string-valued, negative and mismatched prices cannot produce an offer", () => {
    for (const value of [undefined, null, "0", -1, 1]) {
        const p = prices();
        p.offers[0].price = value;
        assert.equal(freeOffer(listing(ID), p, ID), null);
    }
    const p = prices();
    p.offers[0].currencyCode = "USD";
    assert.equal(freeOffer(listing(ID), p, ID), null);
    assert.equal(freeOffer({ ...listing(ID), licenses: [{ ...listing(ID).licenses[0], priceTier: {} }] }, prices(), ID), null);
});

test("a foreign seller or substituted product stops the run", () => {
    assert.throws(() => freeOffer({ ...listing(ID), user: { ...user, uid: "other" } }, prices(), ID));
    assert.throws(() => freeOffer(listing(ID2), prices(), ID));
});

test("category partitioning rejects truncated counts instead of silently losing assets", () => {
    assert.equal(partitions(census(4071), taxonomy).total, 4071);
    const truncated = census(4071);
    truncated.aggregations.categoryPerListingType.buckets.material.docCount = 11053;
    assert.throws(() => partitions(truncated, taxonomy));
    const others = census(4071);
    others.aggregations.categoryPerListingType.othersCount = 1;
    assert.throws(() => partitions(others, taxonomy));
    assert.throws(() => partitions(census(10000), taxonomy));
});

test("parent filters include descendants without overlapping partitions", () => {
    const aggregate = census(2);
    aggregate.aggregations.categoryPerListingType.buckets.material.docCount = 3;
    aggregate.aggregations.categoryPerListingType.buckets.material.category.buckets.child = { docCount: 1 };
    const tree = { results: { material: [{ uid: CATEGORY, slug: "parent", children: [{ uid: "child", slug: "parent--child", children: [] }] }] } };
    const plan = partitions(aggregate, tree);
    assert.equal(plan.groups.length, 1);
    assert.equal(plan.groups[0].count, 3);
    assert.deepEqual(plan.groups[0].ids, [CATEGORY, "child"]);
});

test("repeated or malformed cursors stop pagination", () => {
    const seen = new Set();
    assert.equal(pageCursor(page([listing(ID)], "cursor"), seen), "cursor");
    assert.throws(() => pageCursor(page([listing(ID)], "cursor"), seen));
    assert.throws(() => pageCursor({ results: [] }, new Set()));
    assert.throws(() => pageCursor(page([], "next"), new Set()));
});

test("requests cannot target checkout, an external origin, or another mutation", () => {
    assert.equal(requestPath(`/i/listings/${ID}/add-to-library`, "POST"), `https://www.fab.com/i/listings/${ID}/add-to-library`);
    for (const path of ["https://example.com/i/users/me", "//example.com/i/users/me", "/i/payment/finalize", "/i/users/me", `/i/listings/${ID}/add-to-library?price=0`]) {
        assert.throws(() => requestPath(path, "POST"));
    }
});

test("default run is read-only and leaves progress untouched", async () => {
    const f = fixture();
    const result = await f.runner.run();
    assert.equal(result.error, undefined);
    assert.equal(result.fullCatalogue, true);
    assert.equal(result.candidates, 1);
    assert.equal(f.posts().length, 0);
    assert.equal(f.stored.size, 0);
});

test("Retry-After accepts seconds or an HTTP date and falls back for an invalid value", async t => {
    const now = Date.UTC(2026, 0, 1);
    t.mock.method(Date, "now", () => now);
    for (const [header, delay] of [["45", 45000], [new Date(now + 61000).toUTCString(), 61000], ["invalid", 30000]]) {
        const waits = [];
        let requests = 0;
        const runner = createRunner({
            log: () => {}, sleep: async ms => waits.push(ms),
            fetch: async () => ++requests === 1
                ? new Response(null, { status: 429, headers: { "Retry-After": header } })
                : new Response(null, { status: 401 })
        });
        await runner.run();
        assert.equal(requests, 2);
        assert.deepEqual(waits.filter(ms => ms >= 30000), [delay]);
    }
});

test("real run checks price, confirms acquisition, and resumes without a duplicate POST", async () => {
    const f = fixture();
    const first = await f.runner.run({ dryRun: false });
    assert.equal(first.error, undefined);
    assert.equal(first.added, 1);
    assert.equal(first.fullCatalogue, true);
    const post = f.posts()[0];
    assert.equal(post.options.body.get("offer_id"), OFFER);
    assert.equal(post.options.credentials, "same-origin");
    assert.equal(post.options.redirect, "error");
    assert.equal(post.options.headers["X-CsrfToken"], "test-csrf");
    const second = await f.runner.run({ dryRun: false });
    assert.equal(second.owned, 1);
    assert.equal(second.added, 0);
    assert.equal(f.posts().length, 1);
    const saved = JSON.parse([...f.stored.values()][0]);
    assert.deepEqual(saved.done, [ID]);
    assert.equal(JSON.stringify(saved).includes("test-csrf"), false);
});

test("existing acquired library entries are skipped", async () => {
    const f = fixture({ library: [{ source: "acquired", entitlement: { uid: "license" }, listing: { uid: ID } }] });
    const result = await f.runner.run({ dryRun: false });
    assert.equal(result.owned, 1);
    assert.equal(f.posts().length, 0);
});

test("a live price change excludes the asset without a POST", async () => {
    const f = fixture({ paid: true });
    const result = await f.runner.run({ dryRun: false });
    assert.equal(result.excluded, 1);
    assert.equal(result.fullCatalogue, true);
    assert.equal(f.posts().length, 0);
});

test("an account change stops before the next mutation", async () => {
    const f = fixture({ changeAccount: true });
    const result = await f.runner.run({ dryRun: false });
    assert.match(result.error, /compte Fab a changé/);
    assert.equal(f.posts().length, 0);
});

test("an ambiguous POST or an unconfirmed acquisition is never saved or automatically retried", async () => {
    for (const options of [{ status: 500 }, { status: 429 }, { confirm: false }]) {
        const f = fixture(options);
        const result = await f.runner.run({ dryRun: false });
        assert.ok(result.error);
        assert.equal(result.fullCatalogue, false);
        assert.equal(result.added, 0);
        assert.equal(f.posts().length, 1);
        assert.deepEqual(JSON.parse([...f.stored.values()][0]).done, []);
    }
});

test("local storage failure and HTML challenges stop before mutations", async () => {
    for (const options of [{ storageFailure: true }, { invalidJson: true }]) {
        const f = fixture(options);
        const result = await f.runner.run({ dryRun: false });
        assert.ok(result.error);
        assert.equal(f.posts().length, 0);
    }
});

test("a small trial reports partial coverage", async () => {
    const f = fixture({ ids: [ID, ID2] });
    const result = await f.runner.run({ dryRun: false, limit: 1 });
    assert.equal(result.added, 1);
    assert.equal(result.seen, 1);
    assert.equal(result.fullCatalogue, false);
    assert.equal(f.posts().length, 1);
});

test("a busy second tab blocks all mutations", async () => {
    const runner = createRunner({ fetch: async () => ({ ok: true, status: 200, headers: new Headers({ "Content-Type": "application/json" }), json: async () => ({ isAnonymous: false, uid: "test-account" }) }),
        sleep: async () => {}, log: () => {}, lock: async (_name, action) => action(null) });
    const result = await runner.run({ dryRun: false });
    assert.match(result.error, /autre onglet/);
});
