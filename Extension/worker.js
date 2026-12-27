import { matches, rules } from "./rules.mjs";

const browser = navigator.userAgent.includes("Edg/") ? "edge" : "chrome";
const page = chrome.runtime.getURL("pause.html");
const dnr = chrome.declarativeNetRequest;
let port, state, lastRules, pending;
let queue = Promise.resolve();

function serial(fn) {
  const result = queue.then(fn);
  queue = result.catch(() => {});
  return result;
}

function exchange(action, text) {
  if (!port) {
    port = chrome.runtime.connectNative("app.ultrafocus.bridge");
    port.onMessage.addListener(message => pending?.(message));
    port.onDisconnect.addListener(() => {
      void chrome.runtime.lastError;
      pending?.({error: "Disconnected"});
      port = null;
    });
  }
  return new Promise((resolve, reject) => {
    const deadline = setTimeout(() => {
      port?.disconnect();
      port = null;
      pending = null;
      reject(new Error("Connection timed out"));
    }, 3500);
    pending = reply => {
      clearTimeout(deadline);
      pending = null;
      if (reply.error) reject(new Error(reply.error));
      else resolve(reply.web);
    };
    port.postMessage({action, browser, text, applied: state?.id ?? null,
      ...(state?.id ? {id: state.id} : {})});
  });
}

// A modal shields an already loaded document without losing its form state.
function cover(show, page) {
  const key = "__ultraFocusShield";
  if (!show) {
    window[key]?.remove();
    delete window[key];
    return;
  }
  if (window[key]?.isConnected) return;
  const dialog = document.createElement("dialog");
  dialog.style.cssText = "padding:0!important;border:0!important;max-width:none!important;max-height:none!important;width:100vw!important;height:100vh!important;margin:0!important;";
  dialog.addEventListener("cancel", event => event.preventDefault());
  const frame = document.createElement("iframe");
  frame.src = page + "#shield";
  frame.style.cssText = "border:0;width:100%;height:100%;display:block";
  dialog.append(frame);
  document.documentElement.append(dialog);
  window[key] = dialog;
  dialog.showModal();
  document.querySelectorAll("audio,video").forEach(player => player.pause());
}

async function checkTab(tab, policy) {
  if (!tab?.id || !/^https?:/.test(tab.url) || tab.discarded) return;
  const blocked = !matches(new URL(tab.url).hostname, policy);
  try {
    await chrome.scripting.executeScript({target: {tabId: tab.id}, func: cover, args: [blocked, page]});
  } catch {
    if (blocked) await chrome.tabs.update(tab.id, {url: page + "#" + tab.url}).catch(() => {});
  }
}

async function apply(next) {
  const signature = JSON.stringify([next?.id, next?.sites, next?.passes]);
  if (signature === lastRules) return;
  const previous = await dnr.getSessionRules();
  await dnr.updateSessionRules({removeRuleIds: previous.map(r => r.id), addRules: rules(next, page)});
  if (next?.id) {
    await chrome.storage.session.set({policy: next});
    chrome.alarms.create("expire", {when: Date.parse(next.end)});
  } else {
    await chrome.storage.session.remove("policy");
    await chrome.alarms.clear("expire");
  }
  const tabs = await chrome.tabs.query({url: ["http://*/*", "https://*/*"]});
  await Promise.all(tabs.map(tab => checkTab(tab, next)));
  state = next;
  lastRules = signature;
}

async function sync(action = "web", host) {
  try {
    const next = await exchange(action, host);
    const changed = next.id !== state?.id;
    await apply(next);
    if (changed && next.id) await exchange("web");
    await chrome.action.setBadgeText({text: next.id ? "ON" : ""});
    return next;
  } catch (error) {
    await chrome.action.setBadgeText({text: "!"});
    if (state?.end && Date.parse(state.end) <= Date.now()) await apply(null);
    throw error;
  }
}

chrome.runtime.onMessage.addListener((message, sender, respond) => {
  if (!sender.url?.startsWith(page) || !sender.tab) return;
  serial(async () => {
    const target = new URL(sender.frameId ? sender.tab.url : sender.url.slice(page.length + 1));
    if (!["https:", "http:"].includes(target.protocol)) throw new Error("Invalid address");
    const host = target.hostname;
    if (message.action === "back") {
      // Leave an existing document shielded, preserving any unsaved edits.
      await chrome.tabs.create({windowId: sender.tab.windowId});
      if (!sender.frameId) await chrome.tabs.remove(sender.tab.id);
      return {};
    }
    if (!state?.id) await sync();
    if (matches(host, state)) return {open: true, host};
    const data = await sync(message.action === "allow" ? "allow" : "ask", host);
    return {host, wait: data.wait, open: matches(host, data), end: data.end};
  }).then(respond, () => respond({error: true}));
  return true;
});

chrome.tabs.onUpdated.addListener((id, change, tab) => {
  if (state?.id && change.status === "complete") serial(() => checkTab(tab, state));
});
chrome.tabs.onActivated.addListener(({tabId}) => {
  if (state?.id) serial(async () => checkTab(await chrome.tabs.get(tabId), state));
});
let running = false;
function poll() {
  if (running) return;
  running = true;
  serial(() => sync()).catch(() => {}).finally(() => running = false);
}
chrome.alarms.onAlarm.addListener(poll);
chrome.runtime.onStartup.addListener(poll);
chrome.runtime.onInstalled.addListener(poll);
chrome.action.onClicked.addListener(poll);
chrome.alarms.create("reconnect", {periodInMinutes: 0.5});
serial(async () => {
  const {policy} = await chrome.storage.session.get("policy");
  if (policy && Date.parse(policy.end) > Date.now()) await apply(policy);
  else if (policy) await apply(null);
});
poll();
setInterval(poll, 1500);
