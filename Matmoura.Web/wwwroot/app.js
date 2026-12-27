// The few things the pages need from the browser itself. Loaded in the head, so language and
// appearance are right before anything is drawn.
(() => {
    const root = document.documentElement;
    const saved = key => { try { return localStorage.getItem(key); } catch { return null; } };
    const dark = matchMedia("(prefers-color-scheme: dark)");

    const setTheme = mode => {
        if (mode === "light" || mode === "dark") root.dataset.theme = mode; else delete root.dataset.theme;
        const isDark = mode === "dark" || mode !== "light" && dark.matches;
        document.querySelector("meta[name=theme-color]")?.setAttribute("content", isDark ? "#171612" : "#ffffff");
    };
    const setLanguage = code => {
        root.lang = code;
        root.dir = code === "ar" ? "rtl" : "ltr";
    };

    setLanguage(saved("nxt.language") || (navigator.language || "").split("-")[0]);
    setTheme(saved("nxt.theme"));
    dark.addEventListener("change", () => setTheme(saved("nxt.theme")));

    window.matmoura = {
        setTheme,
        setLanguage,
        language: () => root.lang,

        // Dialogs. A tap outside closes them, like Escape and Android's Back do.
        open(dialog, field) {
            dialog.addEventListener("click", e => {
                if (e.target !== dialog) return;
                const box = dialog.getBoundingClientRect();
                if (e.clientX < box.left || e.clientX > box.right || e.clientY < box.top || e.clientY > box.bottom) dialog.close();
            });
            dialog.showModal();
            const input = field && document.getElementById(field);
            input?.focus();
            input?.select();
        },
        close: dialog => dialog.close(),
        focus: id => document.getElementById(id)?.focus(),
        toTop: () => { const main = document.getElementById("main"); if (main) main.scrollTop = 0; },

        // Files
        pick: input => input.click(),
        // Phone photos are large, so they are made smaller first. This also drops the place and time stored in them.
        async photo(input, longest) {
            const file = input.files[0];
            input.value = "";
            if (!file) return null;
            let picture;
            try { picture = await createImageBitmap(file); } catch { return ""; }
            const scale = Math.min(1, longest / Math.max(picture.width, picture.height));
            const canvas = document.createElement("canvas");
            canvas.width = Math.max(1, Math.round(picture.width * scale));
            canvas.height = Math.max(1, Math.round(picture.height * scale));
            const paper = canvas.getContext("2d");
            paper.fillStyle = "#fff";
            paper.fillRect(0, 0, canvas.width, canvas.height);
            paper.drawImage(picture, 0, 0, canvas.width, canvas.height);
            picture.close();
            return canvas.toDataURL("image/jpeg", 0.85);
        },
        async text(input) {
            const file = input.files[0];
            input.value = "";
            return file ? await file.text() : null;
        },
        async download(name, text) {
            const file = new File([text], name, { type: "application/json" });
            // Home Screen apps on iPhones cannot download, but they can share.
            if (matchMedia("(pointer: coarse)").matches && navigator.canShare?.({ files: [file] })) {
                try { return await navigator.share({ files: [file] }); }
                catch (e) { if (e.name === "AbortError") return; }
            }
            const link = document.createElement("a");
            link.href = URL.createObjectURL(file);
            link.download = name;
            link.click();
            setTimeout(() => URL.revokeObjectURL(link.href), 10000);
        },

        // The app can stay open for days, or in two windows: look at the date and the saved plan again when it comes back.
        watch(app) {
            const back = () => { if (document.visibilityState === "visible") app.invokeMethodAsync("ComeBack"); };
            document.addEventListener("visibilitychange", back);
            window.addEventListener("storage", back);
            // Asks the browser not to clear the plan when it runs low on space.
            navigator.storage?.persist?.().catch(() => { });
        }
    };

    // Lets the app open without a connection.
    if ("serviceWorker" in navigator) navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" }).catch(() => { });
})();
