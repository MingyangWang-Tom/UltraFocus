import assert from "node:assert/strict";
import { matches, rules } from "../Extension/rules.mjs";
const state = { id: "active", sites: [{host:"docs.org"},{host:"demo.net",subdomains:true}], passes:["x.blog.com"] };
const [block, ...allowed] = rules(state, "chrome-extension://id/pause.html");
for (const [host, ok] of Object.entries({
  "docs.org":true, "api.docs.org":false, "docs.org.bad":false, "otherdocs.org":false,
  "a.b.demo.net":true, "demo.net":true, "demoXnet":false, "demo.net.":true,
  "x.blog.com":true, "a.x.blog.com":false, "blog.com":false
})) {
  assert.equal(matches(host, state), ok, host);
  assert.equal(allowed.some(r => new RegExp(r.condition.regexFilter, "i").test("https://" + host + ":8000/page")), ok, host);
}
assert.equal(block.action.type, "redirect");
assert.equal(rules(null).length, 0);
console.log("PASS browser allowlist, domain boundaries, exact exceptions and cleanup");
