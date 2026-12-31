# Matmoura · مطمورة

A spending planner for the phone, in Arabic and English. It plans this month and the next: salary, bills with due dates, things to buy, and groceries. It shows what is left and suggests what to change.

It is a Blazor WebAssembly app without a server. The plan is saved in the browser of the device it is used on, and the app opens without a connection once it has been loaded. Only a message sent from Settings, Feedback leaves it: the text, an email address if one was given, and the app details shown there reach the developer by email.

- **Matmoura.Shared** – the plan, the sums, the suggestions, the texts in both languages and the receipt reader. No user interface.
- **Matmoura.Web** – the pages.
- **Matmoura.Tests** – tests for everything in Shared.

## Run and test

Needs the .NET 10 SDK. Clone with `git clone --recurse-submodules`, or run `git submodule update --init` after cloning.

```bash
dotnet run --project Matmoura.Web
dotnet test Matmoura.Tests
```

## Put online

Every push to `main` is tested and then put on <https://matm0ura.github.io/> by `.github/workflows/ci.yml`. In the repository's Settings → Pages, the source has to be **GitHub Actions**.

Any other static host can serve `publish/wwwroot` as well:

```bash
dotnet publish Matmoura.Web -c Release -o publish
```

Unknown addresses must answer with `index.html`. Cloudflare Pages does this by itself; for GitHub Pages the workflow copies it to `404.html`. The version shown on the About page is in `Directory.Build.props`.

The site can be packaged as an app on <https://www.pwabuilder.com>. For Android without an address bar, put the `assetlinks.json` it creates in `Matmoura.Web/wwwroot/.well-known/`, in place of the empty one. Never commit the signing key or its passwords.

## Good to know

- **New month.** When a month ends, the money left moves on as the starting amount. Unpaid bills and things not bought yet come along; what is paid or bought stays behind. For groceries the planned amount counts as spent, or more if the receipts say so.
- **Savings** are set on the Plan page, with a separate amount for each month. They are taken off what is left, but do not count as an expense.
- **Receipts** are read by Gemini with the user's own key (Settings). The key stays on the device, is sent only to Google, and is never part of a saved copy. Without a key, receipts can be typed in. The model can be chosen in Settings from those Google offers for the key; Automatic uses Google's current Flash model.
- **Saved copies.** My info → Save a copy writes the plan to a file, and Open a saved copy reads it on another device.
- **Texts** are in `Matmoura.Shared/Texts.cs`, English and Arabic side by side. Colours are at the top of `Matmoura.Web/wwwroot/app.css`.
- **Shared parts** (tab bar, profile button, dialogs, choices, toast) come from the [Nxt.UI](https://github.com/RamiAlkhateeb/Nxt.UI) library, a git submodule in `lib/Nxt.UI`. How they look here is set by the `--nxt-*` variables in `app.css`.
- `docs/mockup.html` is the first design, and `design/logo.webp` the original logo.

The font is [Readex Pro](https://github.com/ThomasJockin/readexpro), under the SIL Open Font License (`Matmoura.Web/wwwroot/fonts/OFL.txt`).
