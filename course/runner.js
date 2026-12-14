"use strict";

function display(value) {
  if (typeof value === "string") {
    if (value.length > 500000) throw new Error("输出超过 50 万字符。请减少片段后再运行。");
    return value;
  }
  if (typeof value !== "object" || value === null) return String(value);
  try { return JSON.stringify(value).slice(0, 16000); }
  catch (_) { return Object.prototype.toString.call(value); }
}

function same(actual, expected) {
  if (Array.isArray(expected)) {
    return Array.isArray(actual) && actual.length === expected.length
      && expected.every((item, i) => same(actual[i], item));
  }
  if (expected && typeof expected === "object") {
    return actual !== null && typeof actual === "object" && !Array.isArray(actual)
      && Object.keys(actual).length === Object.keys(expected).length
      && Object.keys(expected).every(k => Object.prototype.hasOwnProperty.call(actual, k) && same(actual[k], expected[k]));
  }
  return actual === expected;
}

function applyEvent(fns, board) {
  const state = board.action ? fns.get("updateBoard")(board.tasks, board.filter, board.action) : board;
  if (!state || !Array.isArray(state.tasks) || !["all", "open", "done"].includes(state.filter))
    throw new Error("操作后需要返回 { tasks, filter }，其中 tasks 是任务数组。");
  const ids = new Set();
  if (state.tasks.length > 200) throw new Error("清单最多保存 200 项。");
  const tasks = Array.from(state.tasks, t => {
    if (!t || !Number.isInteger(t.id) || t.id <= 0 || t.id > 1000000 || ids.has(t.id))
      throw new Error("每条任务都需要独立的数字 id。");
    ids.add(t.id);
    if (typeof t.title !== "string" || t.title.length > 120 || typeof t.done !== "boolean")
      throw new Error("检查任务格式。title 是 120 字以内的字符串，done 是布尔值。");
    return { id: t.id, title: t.title, done: t.done };
  });
  const visible = fns.get("visibleTasks")(JSON.parse(JSON.stringify(tasks)), state.filter);
  if (!Array.isArray(visible) || visible.length > tasks.length || new Set(visible.map(t => t.id)).size !== visible.length
      || Array.from(visible).some(t => !tasks.some(source => same(t, source))))
    throw new Error("visibleTasks 应返回由原任务组成的数组。");
  return { tasks, visible, filter: state.filter };
}

function runWorkshop({ program, cases, verify, targetName, board, traceName }) {
  const exports = new Map(), logs = [], trace = [];
  const logger = (...items) => {
    if (logs.length < 8) logs.push(items.map(display).join(" ").slice(0, 600));
  };
  const localConsole = Object.freeze({ log: logger, warn: logger, error: logger, info: logger, debug: logger });
  try {
    for (const unit of program) {
      const names = unit.legacyName ? [unit.name, unit.legacyName] : [unit.name];
      const lookup = names.map(name => "typeof " + name + ' === "function" ? ' + name + " : null").join(", ");
      const functions = new Function(...unit.helpers, "console",
        '"use strict";\n' + unit.code + "\nreturn [" + lookup + "];"
      )(...unit.helpers.map(name => exports.get(name)), localConsole);
      const fn = functions[0] || functions[1];
      if (typeof fn !== "function") throw new Error("找不到函数 " + unit.name + "。请保留题目中的函数名。");
      if (unit.name === "rangeOffsets" && unit.legacyName === "getStarts") {
        // The earlier course passed clip objects. Keep both call signatures for saved work.
        exports.set("rangeOffsets", functions[0] || (ranges => fn(ranges.map(([inSec, outSec]) => ({ inSec, outSec })))));
        exports.set("getStarts", functions[1] || (clips => fn(clips.map(clip => [clip.inSec, clip.outSec]))));
      } else {
        for (const name of names) exports.set(name, fn);
      }
      if (traceName && unit.name === traceName) {
        const original = exports.get(traceName);
        exports.set(traceName, (...args) => {
          const call = traceName + "(" + args.map(display).join(", ") + ")";
          const value = original(...args);
          const entry = call.slice(0, 320) + "  →  " + display(value).slice(0, 200);
          if (trace.length < 6 && !trace.includes(entry)) trace.push(entry);
          return value;
        });
      }
    }
    const target = exports.get(targetName || program[program.length - 1].name);
    const rows = cases.map(item => {
      try {
        const actual = target(...item.args);
        if (actual && typeof actual.then === "function") throw new Error("这个练习需要同步返回结果。");
        const type = Array.isArray(actual) ? "array" : typeof actual;
        return { value: display(actual), type, pass: verify && same(actual, item.expected) };
      } catch (error) {
        return { error: String(error && error.message || error).slice(0, 800), pass: false };
      }
    });
    if (board) {
      try { return { rows, logs, board: applyEvent(exports, board) }; }
      catch (err) { return { rows, logs, error: String(err && err.message || err).slice(0, 800) }; }
    }
    return { rows, logs, trace };
  } catch (error) {
    return { error: String(error && error.message || error).slice(0, 800), kind: error instanceof SyntaxError ? "syntax" : "runtime", logs };
  }
}
