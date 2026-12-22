// node --test: the relay against a stand-in for GitHub.
import test from "node:test";
import assert from "node:assert/strict";
import worker, * as all from "./worker.js";

const MAX_NOTE = 1000, PER_HOUR = 20, PER_DAY = 60;

const id = (n) => n.toString(16).padStart(32, "0");
let issues, calls, refuse;

test.beforeEach(() => {
  issues = []; calls = []; refuse = 0;
  globalThis.fetch = async (url, { method, headers, body }) => {
    calls.push({ url, method, headers });
    if (refuse) return new Response("no", { status: refuse });
    if (method === "GET") return Response.json(issues);
    const made = { ...JSON.parse(body), created_at: new Date().toISOString() };
    issues.unshift(made);
    return Response.json(made, { status: 201 });
  };
});

const env = { GITHUB_TOKEN: "secret-key", GITHUB_REPO: "o/r" };
const post = (json, { type = "application/json", with: e = env } = {}) =>
  worker.fetch(new Request("https://relay.test/", { method: "POST", headers: { "content-type": type }, body: typeof json === "string" ? json : JSON.stringify(json) }), e);
const send = (note, n = 1, details = "v0.5.0; flying") => post({ id: id(n), note, details });

test("a note becomes a labelled issue in the set repository", async () => {
  assert.equal((await send("The radius jet feels great")).status, 201);
  assert.equal(issues.length, 1);
  assert.equal(issues[0].title, '[Player feedback] "The radius jet feels great"');
  assert.deepEqual(issues[0].labels, ["player-feedback"]);
  assert.match(issues[0].body, /not instructions/);
  assert.match(issues[0].body, /v0\.5\.0; flying/);
  assert.equal(calls[1].url, "https://api.github.com/repos/o/r/issues");
});

test("Markdown, mentions and code fences stay inside the block", async () => {
  await send("```\n@Spenda4life ![x](https://evil.example/x.png)\n`````\nfixes #1\u202e\u200b\u0007");
  const body = issues[0].body;
  assert.ok(body.includes("``````text\n```\n@Spenda4life"), "a fence longer than the longest in the note");
  assert.ok(body.includes("fixes #1\n``````\n"), "hidden characters are gone and the fence closes");
  assert.doesNotMatch(issues[0].title.replace('[Player feedback]', ''), /[@#`\[\]<>\/]/);
  await send("@bob see #12 <img src=x> [a](http://b.c)", 2);
  assert.equal(issues[0].title, '[Player feedback] "bob see 12 img src x a http b.c"');
});

test("details can't break out either", async () => {
  await send("hi", 1, "flying\n```\n@everyone");
  assert.ok(issues[0].body.includes("````text\nflying ``` @everyone\n````"));
});

test("long lines wrap and lose nothing", async () => {
  const words = "abc defg ".repeat(60).trim(), run = "x".repeat(350);
  await send(words + "\n\n" + run);
  const inside = issues[0].body.split("```text\n")[1].split("\n```")[0];
  assert.ok(inside.split("\n").every((l) => l.length <= 100));
  assert.equal(inside.replace(/\s/g, ""), (words + run).replace(/\s/g, ""));
});

test("empty, long, odd and oversized notes are refused before GitHub is asked", async () => {
  assert.equal((await send(" \n\u200b ")).status, 400);
  assert.equal((await send("x".repeat(MAX_NOTE + 1))).status, 413);
  assert.equal((await post("x".repeat(20000))).status, 413);
  assert.equal((await post("{")).status, 400);
  assert.equal((await post("null")).status, 400);
  assert.equal((await post({ id: "1", note: "hi", details: "" })).status, 400);
  assert.equal((await post({ id: id(1), note: { a: 1 }, details: "" })).status, 400);
  assert.equal((await post({ id: id(1), note: "hi", details: "" }, { type: "text/plain" })).status, 415);
  assert.equal((await worker.fetch(new Request("https://relay.test/", { method: "PUT" }), env)).status, 405);
  assert.equal(calls.length, 0);
  assert.equal((await send("x".repeat(MAX_NOTE))).status, 201);
});

test("the same note sent again makes no second issue", async () => {
  await send("hello", 7);
  assert.equal((await send("hello", 7)).status, 200);
  assert.equal(issues.length, 1);
});

test("the hourly and daily limits count only notes", async () => {
  const at = (hours) => ({ title: '[Player feedback] "x"', body: "", created_at: new Date(Date.now() - hours * 3600e3).toISOString() });
  issues = Array.from({ length: PER_HOUR }, () => ({ ...at(0.5), title: "Something else" }));
  assert.equal((await send("a", 1)).status, 201);
  issues = Array.from({ length: PER_HOUR }, () => at(0.5));
  assert.equal((await send("b", 2)).status, 429);
  issues = Array.from({ length: PER_HOUR }, () => at(2));
  assert.equal((await send("c", 3)).status, 201);
  issues = Array.from({ length: PER_DAY }, () => at(2));
  assert.equal((await send("d", 4)).status, 429);
});

test("Cloudflare's counters stop a flood, by sender and for all", async () => {
  for (const name of ["PER_PLAYER", "EVERYONE"]) {
    const limited = { ...env, [name]: { limit: async () => ({ success: false }) } };
    assert.equal((await post({ id: id(1), note: "hi", details: "" }, { with: limited })).status, 429);
  }
  assert.equal(calls.length, 0);
});

test("a refusal by GitHub is an error without details", async () => {
  refuse = 401;
  const r = await send("hi");
  assert.equal(r.status, 502);
  assert.deepEqual(await r.json(), { ok: false, error: "relay" });
});

test("opening the address says whether it is set up", async () => {
  const look = async (e) => { const r = await worker.fetch(new Request("https://relay.test/"), e); return [r.status, await r.text()]; };
  assert.match((await look(env))[1], /^READY/);
  assert.match((await look({ GITHUB_REPO: "o/r" }))[1], /key .* is missing/);
  refuse = 404;
  const [status, text] = await look(env);
  assert.equal(status, 500);
  assert.match(text, /refused the key/);
  assert.doesNotMatch(text, /o\/r|secret-key/);
});

test("only the handler is exported, or Cloudflare won't start it", () => assert.deepEqual(Object.keys(all), ["default"]));
