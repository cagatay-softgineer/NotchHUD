# The NotchHUD server

Collects the benchmark results and frame rates that NotchHUD users choose to share, and tells the app how other PCs do. One Python file, no packages, one SQLite database.

## What it keeps

One row for each PC, under the hash of a random number the PC made up itself: the names of its processor and graphics card, memory size, the scores, and for games in NotchHUD's list the average FPS, 1% low, what the limit was and hours played. The day it was sent, nothing finer.

It keeps no names, no accounts and no addresses, and writes none to a log. Addresses are only used in memory to count requests. With its number a PC can delete everything it sent. Nothing is told about a group of fewer than three PCs, with one exception that each owner decides: PCs sent with `"list": true` (the tick box *Show this PC in the public list*, from version 3.0.2 on) appear one by one on the website with their parts, memory size and scores.

## Reports that help improve NotchHUD

From version 3.1.0 on NotchHUD asks once whether it may send measurements to its developer. PCs that said yes send one report, once a day at most and only when it says something new. It takes the place of the last one, so there is no record of when somebody played:

- the names of the parts, memory and video memory, graphics driver, Windows build, NotchHUD version, temperature limits the parts report, and which sensors give nothing
- the scores of the last benchmark
- for each game in NotchHUD's list: resolution, how high the settings are from 0 to 100, sessions, hours, FPS, 1% and 0.1% low, stutters a minute and what they went together with, what the limit was, load, temperatures, clock, video memory, and how much of the time was throttled or short of memory
- how often NotchHUD's forecasts came true

Text is only taken when it is the name of a part, a game in `games.txt`, or one of the words in `SENSORS`, `CAUSES` and `THROTTLES`. Anything else refuses the report, and games not in the list are dropped. The random number of reports is not the one of shared results, so the two are not filed together. The month is kept, nothing finer, and a report nobody renewed for two years is deleted when the next one arrives or the server starts.

Nothing of this can be asked for over the web, and the website does not use it. On the server itself it can be added up, and `tools/insights.py` turns that into a list of what to do: parts and limits missing from `hardware.json`, silent sensors, card strengths that do not fit, warnings that are often wrong, and FPS by card and settings.

```
docker compose exec notchhud python /app/notchhud_server.py --insights --data /data/notchhud.db > insights.json
python tools/insights.py insights.json
```

## The website

`site/` is NotchHUD's website, served by the same program, in English, Turkish, German and Spanish. English is at the top and the other languages under `/tr/`, `/de/` and `/es/`; each page answers with and without `.html`:

| Page | What it holds |
|---|---|
| `/` | The home page: what NotchHUD does, the themes and the installer's pages |
| `/download` | The installer, the portable file and the zip, with what the installer asks. `release.js` says which version; a test keeps it at the version in `NotchHUD.csproj` |
| `/features` | Every feature, grouped as in the app |
| `/compare` | Up to eight PCs side by side, in four views, and the lists of PCs, graphics cards, processors and games from `/v1/site` |
| `/supported` | Every game and app NotchHUD knows, from `support.js` |
| `/privacy` | What is sent, when, and where it stays |

The English is in the pages; `words.js` has every language, and a test checks that the two say the same. The server puts each language's texts into the pages when it starts, so `/tr/` reads in Turkish without JavaScript, and a search engine finds every language at its own address. A browser in one of these languages also sees the English pages in it. The comparison travels behind `#`: results made with *Copy my result* are compared inside the browser and are only ever in the part of the address that browsers do not send. Links from before the site had pages, such as `/#a=…&b=…` or `/#support`, still lead where they meant. The home page's common questions are in the pages and in their data for search engines.

For search engines and AI assistants the server adds to each page's head: its own address (`canonical`), the address of each language (`hreflang`), a picture and texts for links shared in chats and social media (`og.jpg`, Open Graph and X cards), and schema.org data saying what NotchHUD is (`SoftwareApplication`, free, Windows 10 and 11, the version from `release.js`), what the page is, the way back to the home page and the common questions. It also serves `/sitemap.xml` with all 24 addresses, `/robots.txt`, `/llms.txt` (NotchHUD in short, for AI assistants) and `/.well-known/security.txt`. Write the questions' texts in `words.js` and `index.html` both; the data follows.

The pictures are drawn by NotchHUD (`--setup-art` and the release pictures) and saved as WebP.

Its list of all PCs holds only those whose owner agreed, sorted by points: no number, no day, no games. For everything else the page is told less than the app: only groups of three PCs or more, scores rounded to tens, the spread only from five PCs on, and numbers that stay the same for ten minutes. Names appear only when they look like a real part, games only when they are in `games.txt`, which `tools/make-games.py` writes. It sets no cookies, stores nothing in the browser and loads nothing from elsewhere.

## Run it

```
docker compose up -d --build
```

It listens on port 8787 of the machine itself. Put a web server that adds HTTPS in front, and let it pass `X-Forwarded-For` on, for example with Caddy:

```
notchhud.example.com {
    reverse_proxy 127.0.0.1:8787
}
```

Behind Cloudflare's proxy every visitor seems to come from Cloudflare, and all would share one limit. Tell Caddy whom to believe, and let the firewall accept ports 80 and 443 only from [Cloudflare's addresses](https://www.cloudflare.com/ips/):

```
{
    servers {
        trusted_proxies static 173.245.48.0/20 …
        client_ip_headers CF-Connecting-IP
    }
    log {
        exclude http.log.error
    }
}
notchhud.example.com {
    reverse_proxy 127.0.0.1:8787 {
        header_up X-Forwarded-For {client_ip}
    }
}
```

The `log` part keeps addresses out of Caddy's log when a request fails.

Without Docker: `python notchhud_server.py --host 127.0.0.1 --port 8787 --data notchhud.db`. Set `BEHIND_PROXY=1` only when a web server is in front, otherwise anyone could pretend to be another address.

Then put the address into `COMMUNITY` in `tools/make-games.py`, run it, and push `games.json`: every NotchHUD learns it within a day. To try it first, set `CommunityUrl` in your own `config.json`. The app only talks to `https` addresses, and to this PC.

## Requests

| | |
|---|---|
| `POST /v1/results` | A PC's results. Sent again, they replace the old ones |
| `DELETE /v1/results` | `{"id": …}` deletes them |
| `POST /v1/reports`, `DELETE /v1/reports` | The same for the reports that help improve NotchHUD |
| `GET /v1/compare?cpu=…&gpu=…` | Where PCs lie: all, the same card, the same processor, both |
| `GET /v1/games?gpu=…&game=…` | FPS in games, for everyone and for the same card |
| `GET /v1/site` | Everything the website shows |
| `GET /v1/hello` | Whether it runs |

20 changes an hour and 120 questions a minute from one address. Tests: `python -m unittest server/test_server.py`.
