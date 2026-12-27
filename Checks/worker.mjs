import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {createHash} from "node:crypto";
import {setTimeout as sleep} from "node:timers/promises";

const manifest = JSON.parse(readFileSync(new URL("../Extension/manifest.json", import.meta.url)));
for (const icons of [manifest.icons, manifest.action.default_icon]) {
  for (const [size, file] of Object.entries(icons)) {
    const png = readFileSync(new URL("../Extension/"+file,import.meta.url));
    assert.equal(png.readUInt32BE(16), Number(size));
    assert.equal(png.readUInt32BE(20), Number(size));
  }
}
const id = createHash("sha256").update(Buffer.from(manifest.key,"base64")).digest("hex")
  .slice(0,32).replace(/./g, n=>String.fromCharCode(97+parseInt(n,16)));
const prefix = "chrome-extension://" + id + "/";
assert.ok(readFileSync(new URL("../Setup/Install.ps1",import.meta.url),"utf8").includes(prefix));

const hook = () => ({addListener(fn){ this.run = fn; }});
let rules = [], saved, badge, interval, applied;
const covered = new Map();
const state = {id:"6894ca0f-29c9-4eac-923e-cdb5d7a36a21",end:new Date(Date.now()+60000).toISOString(),sites:[{host:"work.test"}],passes:[]};
const port = {
  onMessage:hook(), onDisconnect:hook(),
  postMessage(request) {
    assert.equal(request.browser,"chrome");
    assert.ok(!JSON.stringify(request).includes("private-query"));
    applied = request.applied;
    if (request.action === "allow") state.passes.push(request.text);
    const web = structuredClone({...state,wait:request.action === "ask" ? 10 : 0});
    queueMicrotask(()=>port.onMessage.run({web}));
  }
};
globalThis.chrome = {
  runtime:{getURL:path=>prefix+path,connectNative:()=>port,onMessage:hook(),onStartup:hook(),onInstalled:hook()},
  alarms:{create(){},clear(){},onAlarm:hook()},
  action:{setBadgeText:({text})=>badge=text,onClicked:hook()},
  tabs:{onUpdated:hook(),onActivated:hook(),query:async()=>[
    {id:1,url:"https://work.test/"},{id:2,url:"https://news.test/"},
  ]},
  scripting:{executeScript:async ({target,args})=>covered.set(target.tabId,args[0])},
  storage:{session:{set:({policy})=>saved=policy,get:async()=>({}),remove:()=>saved=null}},
  declarativeNetRequest:{
    getSessionRules:async()=>rules,
    updateSessionRules:async({removeRuleIds,addRules})=>{
      assert.deepEqual(removeRuleIds,rules.map(r=>r.id)); rules=addRules;
    }
  }
};
globalThis.setInterval=fn=>{ interval=fn; };
await import("../Extension/worker.js");
await sleep(20);
assert.equal(badge,"ON");
assert.equal(applied,state.id);
assert.equal(rules.length,2);
assert.equal(covered.get(1),false);
assert.equal(covered.get(2),true);
const sender={url:prefix+"pause.html#https://news.test/?private-query",frameId:0,tab:{id:2}};
const message=action=>new Promise(resolve=>chrome.runtime.onMessage.run({action},sender,resolve));
assert.equal((await message("ask")).wait,10);
assert.equal((await message("allow")).open,true);
assert.deepEqual(saved.passes,["news.test"]);
assert.equal(covered.get(2),false);
state.id=null;
interval();
await sleep(20);
assert.equal(rules.length,0);
assert.equal(badge,"");
assert.equal(saved,null);
console.log("PASS browser handshake, tab shielding, redirection, pass, expiry and installer identity");
