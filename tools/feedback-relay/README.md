# Feedback relay

The game's **Send feedback** (Esc menu) posts a note here, and this posts it as a GitHub issue. It is one file, `worker.js`, running free on Cloudflare. It exists so that the GitHub key is not in the game, where anyone could dig it out of the download.

## Set it up (once, about 10 minutes)

Notes are posted to this repository's [issues](https://github.com/Spenda4life/all-the-circles/issues?q=label%3Aplayer-feedback), where anyone can read them (the owner's choice, 2026-12-22). The box in the game says so.

**1. Make a GitHub key that can only write issues here.**

1. Open [this page](https://github.com/settings/personal-access-tokens/new?name=All+the+Circles+feedback&description=Posts+player+feedback+as+issues&expires_in=none&issues=write). The name, no expiry and the Issues permission are already filled in.
2. Under **Repository access** choose **Only select repositories** and pick `all-the-circles`.
3. Click **Generate token** and copy it (it starts with `github_pat_`). Keep the page open until step 2 is done: GitHub shows it only once. Don't paste it into a chat or a file: whoever has it can write issues as you, and agents act on your issues. If it ever gets out, delete it on GitHub and make a new one.

**2. Put the relay on Cloudflare.**

1. Click [Deploy to Cloudflare](https://deploy.workers.cloudflare.com/?url=https://github.com/Spenda4life/all-the-circles/tree/main/tools/feedback-relay). Sign up (free) if it asks, and connect your GitHub account: Cloudflare keeps its own copy of the relay in a new repository of yours.
2. Paste the key into **GITHUB_TOKEN**. Leave everything else as it is, and make the new repository private if it offers.
3. Click the deploy button and wait for it to finish.
4. Open the address it gives you, like `https://all-the-circles-relay.<something>.workers.dev`. It should say **READY**. If not, it says what is wrong.

The `<something>` is your account's name on Cloudflare and will be public in the game's code. To change it first: **Workers & Pages**, then **Change** next to **Your subdomain**.

**3. Turn it on in the game.** Put the address in `RelayUrl` in `sim/Feedback.cs` (or give it to an agent; the address is not a secret). While it is empty the menu doesn't show Send feedback. Done 2026-12-22.

To use another repository (a private one, say), change `GITHUB_REPO` in the relay's `wrangler.jsonc`, make a key for that one, and change the line in `game/FeedbackBox.cs` that says notes are public. To stop feedback at once, delete the key on GitHub or the Worker on Cloudflare.

## What it does with a note

- Takes up to 1,000 characters, plus one line about the match, and puts both in the issue as plain text: no links, pictures, @mentions or "fixes #1".
- Titles it `[Player feedback] "first words…"`, labels it `player-feedback`, and says that a player wrote it. GitHub shows the key's owner as the author, so agents must go by that and not by the author ([CLAUDE.md](../../CLAUDE.md)).
- Takes 3 a minute from one address and 20 a minute in all (Cloudflare's counters, approximate), and 20 an hour and 60 a day for everyone together, counted from the issues.
- Uses the sender's IP address only to count, and never stores it or passes it on. Request logs are off.

## Try it without Cloudflare or GitHub

`node --test` in this folder runs its tests. `npx wrangler dev` runs it locally, with `GITHUB_TOKEN`, and `GITHUB_API` for a stand-in, in `.dev.vars`; start the game with `-- --feedbackurl=http://127.0.0.1:8787/`.
