# Security

WpfLens injects code into processes you own and serves it over a named pipe.

- The pipe `\\.\pipe\wpflens-<pid>` is created with `PipeOptions.CurrentUserOnly` on .NET and the default
  owner-only access on .NET Framework, so only the user who runs the app can connect.
- Injection needs `PROCESS_CREATE_THREAD` and memory access to the target, which Windows grants only for
  processes at the same or a lower integrity level running as the same user.
- The agent and bootstrap are copied to `%LOCALAPPDATA%\WpfLens` by content hash before they are loaded.

Report a vulnerability privately through GitHub's **Report a vulnerability** button on
https://github.com/amusleh-spotware-com/wpf-lens/security, not in a public issue.
