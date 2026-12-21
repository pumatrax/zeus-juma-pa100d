// SPDX-License-Identifier: GPL-2.0-or-later
import { createElement as h, useEffect, useState } from "react";

const PANEL_ID = "jumapa100d-panel";
const STYLE_ID = "jumapa100d-styles";
const CALLSIGN_KEY = "jumapa100d.callsign";
const BANDS = { 1: "160m", 2: "80m", 3: "40m", 4: "30m", 5: "20m", 6: "17m", 7: "15m", 8: "12m", 9: "10m" };
const MODES = { S: "STANDBY", O: "OPERATE", 0: "OPERATE" };

const CSS = `
.jpa { --bg:#111318; --panel:#181b22; --edge:#2a2f3a; --text:#e6e8eb; --muted:#8a909c;
  --accent:#3b7dd8; --ok:#34d399; --warn:#fbbf24; --bad:#f87171; --call:#facc15;
  background:linear-gradient(180deg,var(--panel),var(--bg)); border:1px solid var(--edge);
  border-radius:10px; padding:12px; color:var(--text); font:13px/1.3 "Segoe UI",system-ui,sans-serif; }
.jpa * { box-sizing:border-box; }
.jpa-head { display:flex; align-items:center; gap:10px; margin-bottom:10px; }
.jpa-call { background:transparent; border:none; border-bottom:1px dashed transparent; color:var(--call);
  font:800 13px "Segoe UI",sans-serif; letter-spacing:.08em; width:110px; outline:none; }
.jpa-call:focus { border-bottom-color:var(--muted); }
.jpa-title { flex:1; text-align:center; font-weight:700; color:var(--accent); letter-spacing:.12em; text-transform:uppercase; }
.jpa-link { display:flex; align-items:center; gap:6px; padding:3px 10px; border-radius:999px; border:1px solid var(--edge);
  font-weight:700; font-size:11px; color:var(--bad); }
.jpa-link.on { color:var(--ok); }
.jpa-dot { width:8px; height:8px; border-radius:50%; background:currentColor; box-shadow:0 0 6px currentColor; }
.jpa-meter { display:grid; grid-template-columns:1fr 92px; gap:8px; align-items:center; margin:8px 0; }
.jpa-label { font-size:11px; font-weight:700; color:var(--muted); letter-spacing:.1em; margin-bottom:4px; }
.jpa-track { height:22px; background:#070a0e; border:1px solid var(--edge); border-radius:6px; overflow:hidden; }
.jpa-fill { height:100%; background:linear-gradient(90deg,var(--accent),var(--warn) 75%,var(--bad)); transition:width .3s ease; }
.jpa-readout { background:#070a0e; border:1px solid var(--edge); border-radius:6px; text-align:center; padding:4px 0;
  font:700 18px ui-monospace,Consolas,monospace; color:var(--accent); }
.jpa-unit { display:block; font-size:10px; color:var(--muted); font-weight:600; }
.jpa-mode-row { display:grid; grid-template-columns:1fr auto auto; gap:8px; align-items:stretch; margin:12px 0; }
.jpa-mode { background:#070a0e; border:1px solid var(--edge); border-radius:8px; display:flex; align-items:center;
  justify-content:center; font:800 18px ui-monospace,Consolas,monospace; letter-spacing:.1em; }
.jpa-btn { font:inherit; font-weight:700; color:var(--text); background:#1b2531; border:1px solid var(--edge);
  border-radius:8px; padding:8px 14px; cursor:pointer; }
.jpa-btn:hover { border-color:var(--accent); }
.jpa-btn:active { transform:translateY(1px); }
.jpa-stats { display:grid; grid-template-columns:repeat(5,1fr); gap:8px; }
.jpa-stat { background:#070a0e; border:1px solid var(--edge); border-radius:8px; padding:6px; text-align:center; }
.jpa-stat-k { font-size:10px; color:var(--muted); font-weight:700; letter-spacing:.08em; text-transform:uppercase; }
.jpa-stat-v { font:700 16px ui-monospace,Consolas,monospace; margin-top:2px; }
.jpa-band-row { display:grid; grid-template-columns:auto 1fr auto; gap:10px; align-items:center; margin-top:12px; }
.jpa-band-row label { font-size:11px; font-weight:700; color:var(--muted); letter-spacing:.1em; }
.jpa-select { font:inherit; font-weight:700; color:var(--text); background:#070a0e; border:1px solid var(--edge);
  border-radius:8px; padding:7px 10px; }
.jpa-bands { display:grid; grid-template-columns:repeat(9,1fr); gap:6px; }
.jpa-band-btn { padding:6px 0; font-size:12px; text-align:center; }
.jpa-band-btn.active { border-color:var(--accent); background:#1f3a5c; color:#fff; }
.jpa-gain { display:flex; align-items:center; gap:10px; }
.jpa-gain-btn { width:44px; padding:4px 0; font-size:18px; line-height:1; }
.jpa-gain-btn:disabled { opacity:.4; cursor:default; }
.jpa-gain-val { font:700 16px ui-monospace,Consolas,monospace; min-width:24px; text-align:center; color:var(--accent); }
.jpa-alarm-row { display:grid; grid-template-columns:1fr auto; gap:8px; align-items:center; margin-top:12px; }
.jpa-status { background:#070a0e; border:1px solid var(--edge); border-radius:8px; padding:8px 10px; font-weight:700; color:var(--ok); }
.jpa-status.alarm { color:var(--bad); }
.jpa-error { color:var(--bad); font-size:12px; min-height:16px; margin-top:8px; }
.jpa-check { display:flex; align-items:center; gap:6px; font-weight:600; cursor:pointer; }
.jpa-muted { font-size:11px; color:var(--muted); }
`;

function injectStyles() {
  if (document.getElementById(STYLE_ID)) return;
  const style = document.createElement("style");
  style.id = STYLE_ID;
  style.textContent = CSS;
  document.head.appendChild(style);
}

const fmt = (v, d) => (typeof v === "number" ? v.toFixed(d) : "---");
const pct = (value, max) => Math.max(0, Math.min(100, (value / max) * 100)) + "%";
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

async function readError(response) {
  const text = await response.text();
  return text || `HTTP ${response.status}`;
}

function JumaPanel({ api }) {
  const [status, setStatus] = useState(null);
  const [online, setOnline] = useState(false);
  const [error, setError] = useState("");
  const [callsign, setCallsign] = useState(() => localStorage.getItem(CALLSIGN_KEY) || "CALLSIGN");
  const [portInfo, setPortInfo] = useState({ port: "", available: [] });
  const [follow, setFollow] = useState({ enabled: false, radioAvailable: false });

  const loadFollow = async () => {
    try {
      const r = await api.callBackend("GET", "/follow");
      if (!r.ok) throw new Error(await readError(r));
      setFollow(await r.json());
    } catch (e) {
      setError(e.message);
    }
  };

  useEffect(() => { loadFollow(); }, [api]);

  const loadPorts = async () => {
    try {
      const r = await api.callBackend("GET", "/port");
      if (!r.ok) throw new Error(await readError(r));
      setPortInfo(await r.json());
    } catch (e) {
      setError(e.message);
    }
  };

  useEffect(() => { loadPorts(); }, [api]);

  useEffect(() => {
    let alive = true;
    (async () => {
      while (alive) {
        try {
          const r = await api.callBackend("GET", "/status");
          if (!r.ok) throw new Error(await readError(r));
          const body = await r.json();
          if (!alive) return;
          setStatus(body);
          setOnline(true);
          setError("");
        } catch (e) {
          if (!alive) return;
          setOnline(false);
          setError(e.message);
        }
        await sleep(500);
      }
    })();
    return () => { alive = false; };
  }, [api]);

  const send = async (method, path) => {
    try {
      const r = await api.callBackend(method, path);
      if (!r.ok) throw new Error(await readError(r));
      setError("");
    } catch (e) {
      setError(e.message);
    }
  };

  const changePort = async (name) => {
    await send("POST", `/port/${encodeURIComponent(name)}`);
    await loadPorts();
  };

  const toggleFollow = async (enabled) => {
    await send("POST", `/follow/${enabled}`);
    await loadFollow();
  };

  const s = status || {};
  const mode = MODES[s.state] || s.state || "---";
  const alarms = s.alarms || [];
  const portOptions = [...new Set([portInfo.port, ...portInfo.available].filter(Boolean))];
  const onCallsign = (e) => {
    setCallsign(e.target.value);
    localStorage.setItem(CALLSIGN_KEY, e.target.value.trim());
  };

  return h("div", { className: "jpa" },
    h("div", { className: "jpa-head" },
      h("input", { className: "jpa-call", value: callsign, onChange: onCallsign, title: "Your callsign", spellCheck: false }),
      h("span", { className: "jpa-title" }, "JUMA PA-100D"),
      h("span", { className: "jpa-link" + (online ? " on" : "") },
        h("span", { className: "jpa-dot" }),
        online ? "ONLINE" : "OFFLINE")),

    h("div", { className: "jpa-meter" },
      h("div", null,
        h("div", { className: "jpa-label" }, "POWER"),
        h("div", { className: "jpa-track" },
          h("div", { className: "jpa-fill", style: { width: typeof s.forwardPower === "number" ? pct(s.forwardPower, 100) : "0%" } }))),
      h("div", { className: "jpa-readout" }, fmt(s.forwardPower, 0), h("span", { className: "jpa-unit" }, "WATTS"))),

    h("div", { className: "jpa-meter" },
      h("div", null,
        h("div", { className: "jpa-label" }, "SWR (1 – 3)"),
        h("div", { className: "jpa-track" },
          h("div", { className: "jpa-fill", style: { width: typeof s.swr === "number" ? pct(Math.max(0, s.swr - 1), 2) : "0%" } }))),
      h("div", { className: "jpa-readout" }, fmt(s.swr, 2), h("span", { className: "jpa-unit" }, "RATIO"))),

    h("div", { className: "jpa-mode-row" },
      h("div", { className: "jpa-mode", style: { color: mode === "STBY" ? "var(--warn)" : "var(--ok)" } }, mode),
      h("button", { className: "jpa-btn", style: { color: "var(--ok)" }, onClick: () => send("POST", "/operate") }, "OPER"),
      h("button", { className: "jpa-btn", style: { color: "var(--warn)" }, onClick: () => send("POST", "/standby") }, "STBY")),

    h("div", { className: "jpa-stats" },
      h(Stat, { k: "Temp", v: s.paTemp != null ? `${fmt(s.paTemp, 0)}°${s.tempUnit || ""}` : "---" }),
      h(Stat, { k: "Fan", v: s.fanSpeed ?? "---" }),
      h(Stat, { k: "Voltage", v: fmt(s.volts, 1) + " V" }),
      h(Stat, { k: "Amps", v: fmt(s.amps, 1) + " A" }),
      h(Stat, { k: "Gain", v: s.gainLevel ?? "---" })),

    h("div", { className: "jpa-band-row" },
      h("label", null, "BAND"),
      h("div", { className: "jpa-bands" },
        Object.entries(BANDS).map(([n, label]) => h("button", {
          key: n,
          className: "jpa-btn jpa-band-btn" + (Number(n) === s.band ? " active" : ""),
          onClick: () => send("POST", `/band/${n}`),
        }, label)))),

    h("div", { className: "jpa-band-row" },
      h("label", null, "GAIN"),
      h("div", { className: "jpa-gain" },
        h("button", {
          className: "jpa-btn jpa-gain-btn",
          disabled: !(s.gainLevel > 1),
          onClick: () => send("POST", `/gain/${s.gainLevel - 1}`),
        }, "-"),
        h("span", { className: "jpa-gain-val" }, s.gainLevel ?? "---"),
        h("button", {
          className: "jpa-btn jpa-gain-btn",
          disabled: !(s.gainLevel < 4),
          onClick: () => send("POST", `/gain/${s.gainLevel + 1}`),
        }, "+"))),

    h("div", { className: "jpa-alarm-row" },
      h("div", { className: "jpa-status" + (alarms.length ? " alarm" : "") },
        alarms.length ? alarms.join(", ").replaceAll("_", " ").toUpperCase() : (status ? "OK" : "---")),
      h("button", { className: "jpa-btn", onClick: () => send("POST", "/clear-alarm") }, "CLR")),

    h("div", { className: "jpa-band-row jpa-port-row" },
      h("label", { htmlFor: "jpa-port" }, "PORT"),
      h("select", {
        id: "jpa-port",
        className: "jpa-select",
        value: portInfo.port || "",
        onChange: (e) => changePort(e.target.value),
      }, portOptions.map((p) => h("option", { key: p, value: p }, p))),
      h("button", { className: "jpa-btn", onClick: loadPorts }, "Refresh")),

    h("div", { className: "jpa-band-row jpa-follow-row" },
      h("label", { htmlFor: "jpa-follow" }, "FOLLOW"),
      h("label", { className: "jpa-check" },
        h("input", {
          id: "jpa-follow",
          type: "checkbox",
          checked: follow.enabled,
          disabled: !follow.radioAvailable && !follow.enabled,
          onChange: (e) => toggleFollow(e.target.checked),
        }),
        " Follow ZeusSDR band"),
      h("span", { className: "jpa-muted" }, follow.radioAvailable ? "" : "radio unavailable")),

    h("div", { className: "jpa-error" }, error));
}

function Stat({ k, v }) {
  return h("div", { className: "jpa-stat" },
    h("div", { className: "jpa-stat-k" }, k),
    h("div", { className: "jpa-stat-v" }, v));
}

export function register(api) {
  injectStyles();
  const Panel = () => h(JumaPanel, { api });
  api.registerPanel({ id: PANEL_ID, component: Panel });
}

export { PANEL_ID };
export default register;
