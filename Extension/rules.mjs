export function matches(host, state) {
  host = host.toLowerCase().replace(/\.$/, "");
  return !state?.id || state.passes.includes(host) ||
    state.sites.some(s => host === s.host || (s.subdomains && host.endsWith("." + s.host)));
}

export function rules(state, page) {
  if (!state?.id) return [];
  const hosts = [...state.sites, ...state.passes.map(host => ({host}))];
  return [{
    id: 1, priority: 1,
    action: {type: "redirect", redirect: {regexSubstitution: page + "#\\0"}},
    condition: {regexFilter: "^https?://.*", resourceTypes: ["main_frame"]}
  }, ...hosts.map(({host, subdomains}, i) => ({
    id: i + 2, priority: 2, action: {type: "allow"},
    condition: {
      regexFilter: "^https?://([^/?#@]*@)?" + (subdomains ? "([a-z0-9_-]+\\.)*" : "") +
        host.replace(/\./g, "\\.") + "\\.?(:[0-9]+)?(/|$)",
      resourceTypes: ["main_frame"]
    }
  }))];
}
