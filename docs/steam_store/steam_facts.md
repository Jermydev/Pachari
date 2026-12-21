# Steam's own rules for the store page (read on December 20, 2026)

Everything here comes from Valve's public Steamworks documentation; the link is behind each part. Where a number comes from
somewhere else, it says so. Read the pages again before the final upload, Valve changes them now and then.

What to set for achievements, cloud saves and the friends line is in [steam_setup.md](../steam_setup.md).

## Pictures Steam needs

Source: [Store assets](https://partner.steamgames.com/doc/store/assets),
[store pictures](https://partner.steamgames.com/doc/store/assets/standard),
[library pictures](https://partner.steamgames.com/doc/store/assets/libraryassets),
[icons](https://partner.steamgames.com/doc/store/assets/community),
[event pictures](https://partner.steamgames.com/doc/store/assets/eventassets).

| Picture | Size in pixels | Needed? | Where players see it, and the rule |
|---|---|---|---|
| Header capsule | 920 x 430 | Yes | Top of the store page, recommendations. Art and game name only. |
| Small capsule | 462 x 174 | Yes | Search results and lists. Steam also makes 184 x 69 and 120 x 45 from it, so the name should nearly fill it. |
| Main capsule | 1232 x 706 | Yes | The big carousel on the front page. Art and game name only. |
| Vertical capsule | 748 x 896 | Yes | Seasonal sales and sale pages. Art and game name only. |
| Screenshots | 1920 x 1080 or larger, 16:9 | At least 5 | Only the game itself. See below. |
| Page background | 1438 x 810 | No | Behind the store page. Calm, so it does not fight with the text. Steam tints it. Left empty, Steam uses the last screenshot. |
| Library capsule | 600 x 900 | Yes | The player's library. Must show the logo. Steam also makes 300 x 450. |
| Library header | 920 x 430 | Yes | The player's library. Same rule; left empty, Steam takes the store's header capsule. |
| Library hero | 3840 x 1240, PNG | Yes | Top of the game's library page. **No text and no logo at all.** Important things inside the middle 860 x 380. Steam also makes 1920 x 620. |
| Library logo | 1280 wide and/or 720 tall, PNG, see-through | Yes | Lies over the hero. Only the logo. Its place is chosen on the site: bottom left, or centered at the top, middle or bottom. |
| Shortcut icon | 256 x 256 (or 512), PNG or ICO | Yes | Desktop shortcut. |
| App icon | 184 x 184, JPG | Yes | Library list, chat, messages. |
| Event cover | 800 x 450 | For each event | News and events. Can wait until the first post. |
| Event header | 1920 x 622 | No | Top of an event. |
| Bundle header | 707 x 232 | Only for a bundle | Not needed now. |
| Trailer picture | 1920 x 1080, JPG or PNG | No | Must be a frame of the trailer itself. |
| Achievement pictures | 256 x 256, two for each | Yes, 60 pairs | Size from [steam_setup.md](../steam_setup.md), not checked again here. Made, see [achievements](achievements). |

## What may be on a capsule

Source: [Rules for pictures](https://partner.steamgames.com/doc/store/assets/rules).

- Allowed: art, the game's name, an official subtitle. Nothing else.
- Not allowed: review scores, awards, discount words, "wishlist now", dates, other products, any other words.
- The art must be fine for everybody (PG-13), and the name must be easy to read.
- Words about an update go into an "artwork override", which ends after 14 days at the latest.
- A page that breaks these rules can be shown less and is left out of Steam's sales.

## Screenshots

Source: [Store pictures](https://partner.steamgames.com/doc/store/assets/standard),
[review process](https://partner.steamgames.com/doc/store/review_process).

- Only the game itself: no concept art, no film pictures, no marketing words on them, no awards.
- Menus only if they are a special part of the game. For us the skill pages ARE the game; leave out settings and the title screen.
- Mark some as fine for all ages. One page says at least four, the review page says at least five. **Mark five or more.**
- Mark at least five as gameplay. The first five are used in other places of the store, so the order matters.

## Text

Source: [Description](https://partner.steamgames.com/doc/store/page/description),
[store page](https://partner.steamgames.com/doc/store/page).

- Short description: plain text, no line breaks. Valve's page only says "a few hundred characters". Other sites say 300, one says
  250. **Ours has 271, with the story in it, so it fits 300 but not 250. The counter in the editor decides; if it says 250, drop the last sentence ("Rebuild a town, clear dungeons, join weekend raids.").**
- About This Game: headings, bold and lists are fine, long blocks of text are not. Each picture in it under 5 MB, all
  screenshots and GIFs together under 15 MB.
- No links to other sites, no fake Steam buttons, no prices, no "out now" or dates, no reviews or awards in the text.
- The name must be the same everywhere. It cannot be changed after the review before release.
- Everything listed must be in the version that is sent in.

## Tags

Source: [Tags](https://partner.steamgames.com/doc/store/tags).

- At least 5 before release, up to 20 count. The first 15 count more in some filters, the first 5 describe the game.
- Order them on the site in Tag Wizard (Edit Store Page, Basic Info, Tags).

## AI

Source: [Content survey](https://partner.steamgames.com/doc/gettingstarted/contentsurvey).

- AI content that ships with the game and that players see or hear must be named: Valve lists artwork, sound, story and translation.
- "Pre-generated" is made with AI before the game ships. "Live-generated" is made while the game runs. **Pachari has only
  pre-generated content**; nothing is made by AI while you play.
- Valve says the section is not about AI tools that only save time while making the game, such as help with code. The form was
  made clearer about this in January 2026
  ([PC Gamer](https://www.pcgamer.com/software/ai/steam-updates-ai-disclosure-form-to-specify-that-its-focused-on-ai-generated-content-that-is-consumed-by-players-not-efficiency-tools-used-behind-the-scenes/)).
  We name the code anyway, because it is honest.
- What we write is shown to players on the store page. Some answers can't be changed after the review without writing to Steam.
- We promise that nothing in it breaks the law or copies somebody else's work.

## Trailer

Source: [Trailers](https://partner.steamgames.com/doc/store/trailer).

- Up to 1920 x 1080, 16:9, 30 or 60 frames a second, 5,000 Kbps or more, MP4 (H.264) with AAC sound at 44.1 or 48 kHz.
- The first trailer should mostly show the real game with its interface. People may give it less than 10 seconds, often without sound.
- Steam cuts a 6 second preview from six places of the first trailer by itself. So every part should look good alone.
- The game cannot be released while a trailer is still being converted.

## Dates

| What | Time | Source |
|---|---|---|
| After paying the app fee, until the first release | 21 days | [Onboarding](https://partner.steamgames.com/doc/gettingstarted/onboarding) |
| Check of tax papers | up to 30 days | same page |
| Review of the store page, and later of the build | send it 7 working days before; a review takes 1 to 5 days | [Coming soon](https://partner.steamgames.com/doc/store/coming_soon), onboarding |
| Coming soon page public before release | at least 2 weeks | Coming soon |
| Changing the release date | possible until 2 weeks before it | [Release dates](https://partner.steamgames.com/doc/store/release_dates) |

- Valve's advice for the coming soon page is to open it as soon as you are ready, so people can put the game on their wishlist
  ([Wishlists](https://partner.steamgames.com/doc/marketing/wishlist)). They get a message when it is released.
- No fixed number of wishlists is needed before Steam shows the game.
- The date can be shown as a day, a month, three months, a year, or only "Coming soon". "Q2 2027" or "Q3 2027" can be narrowed later.

**For a release in June or July 2027:** the page can go up as soon as pictures, text and five screenshots are ready. The trailer can follow.
Last safe days for a release on June 30: send the build in by June 18, have the coming soon page public by June 15 at the very latest,
and settle the date by June 15.
