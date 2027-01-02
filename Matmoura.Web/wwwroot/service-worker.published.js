// Keeps the whole app on the phone, so it opens without a connection. A new version is downloaded in the
// background as one piece and is used the next time the app opens. Other sites (Gemini) are never kept.
self.importScripts("./service-worker-assets.js");

const PREFIX = "matmoura-";
const CACHE = PREFIX + self.assetsManifest.version;
const KEEP = /\.(wasm|js|dat|json|css|woff2|png|webmanifest|html)$/;
const SKIP = /^service-worker|^\.well-known\/|^screenshots\/|^_content\/Nxt\.UI\/(?!nxt\.css|nxt-overlay\.js|nxt-error\.js)/; // The first ones are for stores and installing. Nxt.UI also brings a font, logos and scripts this app does not use
const scope = self.registration.scope;
const files = self.assetsManifest.assets.filter(asset => KEEP.test(asset.url) && !SKIP.test(asset.url));
const page = new URL("index.html", scope).href;

self.addEventListener("install", event => event.waitUntil(install()));
self.addEventListener("activate", event => event.waitUntil(activate()));
self.addEventListener("fetch", event => {
    const url = event.request.url.split(/[?#]/)[0];
    if (event.request.method !== "GET" || !url.startsWith(scope)) return;
    event.respondWith(kept(event.request.mode === "navigate" ? page : url, event.request));
});

async function install() {
    const cache = await caches.open(CACHE);
    await Promise.all(files.map(async asset => {
        const url = new URL(asset.url, scope).href, isPage = url === page;
        // Hosts may add to the page or answer it from another address, so only the other files are checked against their hash.
        const response = await fetch(url, isPage ? { cache: "no-cache" } : { cache: "no-cache", integrity: asset.hash });
        if (!response.ok) throw new Error(`${asset.url}: ${response.status}`);
        // A redirected answer may not be used for opening a page, a copy of it may.
        await cache.put(url, isPage ? new Response(await response.blob(), { headers: { "Content-Type": "text/html; charset=utf-8" } }) : response);
    }));
    await self.skipWaiting();
}

async function activate() {
    // The version before this one stays until the next update: the app may be starting from it right now.
    const older = (await caches.keys()).filter(key => key.startsWith(PREFIX) && key !== CACHE).slice(0, -1);
    await Promise.all(older.map(key => caches.delete(key)));
    await self.clients.claim();
}

async function kept(url, request) {
    return await (await caches.open(CACHE)).match(url) || await caches.match(url) || fetch(request);
}
