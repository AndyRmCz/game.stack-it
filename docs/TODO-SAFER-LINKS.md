# Challenge links that look safe

Players say challenge links look like a virus or a scam. The main reason is the address:
`https://gamestack-it-production.up.railway.app/c/K7QX9PA`. It is long, doesn't say "Milli", and
sits on a free hosting domain (`up.railway.app`) that scam sites also use, so chat apps and
careful users distrust it. The link preview itself works: the score image loads (checked on
2026-12-04, 86 KB).

Work top to bottom: step 1 matters most, and steps 2 and 3 don't need it.

## 1. Our own domain (biggest win)

- [ ] Buy a short domain that matches the game, for example `milli.gg`, `playmilli.com` or
      `getmilli.app` (about $10–15 a year).
- [ ] Railway ▸ api service ▸ *Settings ▸ Networking* ▸ **Custom Domain**: add it, then create
      the DNS record Railway shows at the domain registrar. Railway sets up HTTPS for free.
- [ ] Railway variable `PUBLIC_BASE_URL=https://<domain>`. New challenge links use it at once,
      and `/.well-known/apple-app-site-association` and `/.well-known/assetlinks.json` are served
      on the new domain automatically.
- [ ] Check `https://<domain>/` and `https://<domain>/.well-known/assetlinks.json` in a browser.
- [ ] App: set `AppConfig.apiBaseUrl` to the new domain, then build new Android and iOS
      versions. The link domain comes from that setting (`BuildHooks.cs` adds `applinks:<host>`
      on iOS, `DeepLinkManifest` writes the Android App Link host). Until players update, links
      on the new domain open the web page first, whose button still opens the app.
- [ ] Old links keep working: Railway keeps the `up.railway.app` address too. Don't remove it.
- [ ] In the App Store version page, set **Marketing URL** to the new domain (also what AdMob
      reads to find `app-ads.txt` for iOS). In Play Console, set the website to it too.
- [ ] AdMob ▸ Apps ▸ app-ads.txt: check both apps are verified on the new domain (takes about a day).

## 2. Share text that says what the link is (small app change)

Now: `I stacked 12 in Milli. Can you beat me? Code K7QX9PA` plus a bare link
(`share.text` in `unity/Assets/_Project/Resources/StackIt/strings.csv`). Proposed:

> 🧱 I stacked 12 in Milli! Beat me on the same blocks: [link]
> Free on the App Store & Google Play · code K7QX9PA

- [ ] Update `share.text` (en and es) and `friends.share_text` the same way.

## 3. A landing page that builds trust (server only, no app build)

`backend/app/web/pages.py` (`challenge_page`, `home_page`, `not_found_page`):

- [ ] Use the official App Store and Google Play badges instead of plain pills.
- [ ] Add one line: "Milli is a free stacking game. This link only opens the game or its store page."
- [ ] Never redirect automatically: the page waits for a tap. Keep it that way.

## 4. Check the domain's reputation once

- [ ] Look up the domain at `https://transparencyreport.google.com/safe-browsing/search`. Some
      antivirus and carrier filters flag shared `*.up.railway.app` addresses because of other
      people's sites, one more reason for step 1.

## Related, from the challenge link review (2026-12-03)

- [ ] Railway `IOS_APP_STORE_URL=https://apps.apple.com/app/id<Apple ID>`: while it's empty, iPhone
      users without the app get no App Store button.
- [ ] iPhone landing page: make the main button go straight to the App Store, with a small
      "Open in Milli" link (today it tries `milli://` first and Safari shows an error).
- [ ] "Challenge not found" page: pick the store by phone (it always offers Google Play).
- [ ] iOS has no install referrer: add "Copy code" on the page so a new iPhone player can enter
      the challenge after installing.
