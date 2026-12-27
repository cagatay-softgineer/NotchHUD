# Tests

```
powershell -ExecutionPolicy Bypass -File tests/run.ps1
```

This builds the app with its tests as one console program and runs every suite as a process of its own, four at a time, plus the tests of the comparison server. It takes about two minutes and needs the .NET 10 SDK, Python 3 and a desktop session (some windows appear for a moment). It does not need administrator rights.

- **Nothing of yours is touched.** Each suite gets an empty data folder under `%TEMP%\NotchHUD-tests` and a frame trace with a name of its own, so a NotchHUD that is running keeps its FPS. The switch is `#if TESTS` in `Program.cs` and `FrameTracker.cs`.
- `-Only learn,fix` runs some suites. `NotchHUD.Tests.exe` in `tests/bin/…` without arguments lists all of them, also some that the script leaves out: `perf` (processor time and redraws in five scenes), `soak` (memory that is never given back), `events <history.json> <language>` (what stays untranslated in a history) and `live <folder>` (a session from start to end with invented frames).
- `-Java <java.exe>,…` measures the pauses of Java against Java's own log, for as many versions as you give. Without it, the `java.exe` in the path is used.
- `-Online` adds the suite that talks to the public comparison server.
- `-Real <folder>` uses a copy of a real data folder instead of the made-up `tests/data`. Never commit one: a history names the games somebody plays and when.

`data/Alloc.class` is `data/Alloc.java` compiled for Java 8; it only allocates memory so that Java has something to tidy up.
