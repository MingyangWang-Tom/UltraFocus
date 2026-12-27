const allow = document.querySelector("#allow");
const context = document.querySelector("#context");
document.querySelector("#back").onclick = () => chrome.runtime.sendMessage({action: "back"});
let timer;
async function ask(action) {
  clearTimeout(timer);
  allow.disabled = true;
  const result = await chrome.runtime.sendMessage({action}).catch(() => null);
  if (!result || result.error) {
    context.textContent = "Reconnect to UltraFocus to continue.";
    timer = setTimeout(() => ask("ask"), 2500);
    return;
  }
  if (result.open) {
    const target = location.hash.slice(1);
    if (window === top && /^https?:\/\//i.test(target)) location.replace(target);
    return;
  }
  const mins = Math.ceil((Date.parse(result.end) - Date.now()) / 60000);
  context.textContent = result.host + " is outside your list. You have " + mins + " min left.";
  allow.disabled = result.wait > 0;
  allow.textContent = "Allow for this session" + (result.wait ? " · " + result.wait + "s" : "");
  timer = setTimeout(() => ask("ask"), result.wait ? 1000 : 3000);
}
allow.onclick = () => ask("allow");
ask("ask");
