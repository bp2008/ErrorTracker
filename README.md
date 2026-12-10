# ErrorTracker
A light-weight event/error tracking service written in C#.  This is supposed to be an alternative to using an email client like Thunderbird to monitor errors and other events from .NET Framework applications.  Many commercial services offer this type of product, and there are even some free ones, but none quite matched my needs.

## Server Installation
ErrorTrackerServer is a Windows Service with a built-in service manager GUI.

### Prerequisite: PostgreSQL server

Install a PostgreSQL database server somewhere that will be accessible to the ErrorTracker service (on the same machine is ideal).  Take note of the password you create for the `postgres` user.

### ErrorTracker Installation

1) Download a server release from the [releases page](https://github.com/bp2008/ErrorTracker/releases) and extract to a folder of your choosing.
2) Run ErrorTrackerServer.exe

![Screenshot](https://user-images.githubusercontent.com/5639911/164052175-30a9122c-9d5b-40b7-b449-b5bf0852d0a5.png)

3) Press "Configure PostgreSQL" and enter the password you created for the `postgres` user into the "Existing Admin Pass" field.  Modify other form fields if necessary, then click OK.  This will create a role (a.k.a. user) named "errortracker" in your PostgreSQL server and create a database named "ErrorTracker" owned by the "errortracker" role.

4) Press "Install Service", then "Start Service".  

A copy of the `Settings.cfg` file will be written in the program's data folder.

By default, the embedded web server listens on port `80` (HTTP) and `443` (HTTPS).  If you are using these ports for other services, stop the service, click the "Open Data Folder" button, and edit `Settings.cfg` to change the port numbers.  To disable the HTTP or HTTPS interfaces, assign a port number of `-1`.

The configuration file also contains a number of other settings as well as your User List and Project List, but it is recommended not to edit these values directly.  The **web interface** provides safer access to the configuration.

5) With the service running, access the **web interface** by connecting to your local machine on the specified HTTP port.  E.g. http://127.0.0.1/

6) Log in with user name `admin` and password `admin`.

7) You should now be viewing the "Client Home" page, where you may **change the default admin password** to something more secure.

8) To edit the server configuration and manage users and projects, choose the "Admin" menu item at the top.

## Client Installation
`ErrorTrackerClient.dll` is a light-weight library built on .NET Standard 2.0 which makes it easy to robustly submit events to ErrorTracker.

1) Download a client release from from the [releases page](https://github.com/bp2008/ErrorTracker/releases) and include `ErrorTrackerClient.dll` as a dependency in your .NET project.

2) Somewhere in your .NET project, create a static instance of the `ErrorClient` class.

```cs
private static ErrorClient client = new ErrorClient(
    JsonConvert.SerializeObject, 
    () => "https://127.0.0.1/Submit?p=MyProject&k=f90ez8feZSFe90sifesLJszfE8", 
    () => "C:\\ErrorTrackerTemp\\",
    false // Change to true if using TLS for submissions and your ErrorTracker server's TLS certificate is not trusted.
);
```
The constructor takes 3 required arguments and one optional:

The first argument should be a reference to the `JsonConvert.SerializeObject` method from JSON.NET.  `ErrorTrackerClient.dll` wasn't built with a JSON.NET dependency, so you can supply your own version without a version conflict.

The second argument should be a function (or lambda expression) which returns the event submission URL for your project (see **Your First Project** section below).

The third argument should be a function (or lambda expression) which returns the path to a directory on a local hard drive where the client can save events temporarily if the ErrorTracker server is unreachable.  The client will automatically try again to submit these events until they succeed.  Don't worry, ErrorTrackerServer also has logic to reject duplicate submissions.

The 4th argument should be true if you need the ErrorClient to accept an untrusted TLS certificate from the ErrorTracker server.

3) Submit an Event

```cs
try
{
  int.Parse("Not an integer");
}
catch (Exception ex)
{
  Event ev = new Event(EventType.Error, "Unhandled Exception", ex.ToString());
  ev.SetTag("Machine Name", Environment.MachineName);
  
  // To submit on the current thread, just call: client.SubmitEvent(ev);
  // As an example, we'll submit from a background thread using .NET's built-in thread pool.
  System.Threading.ThreadPool.QueueUserWorkItem((arg) => { client.SubmitEvent(ev); });
}
```

### HTML Messages

An event's message is plain text by default.  Pass `true` as the 4th constructor argument to send an HTML fragment instead:

```cs
Event ev = new Event(EventType.Info, "Daily Report", "<b>42</b> widgets processed.<br /><a href=\"https://example.com/report\">Full report</a>", true);
```

HTML messages are sanitized by the server every time they are displayed, using [HtmlSanitizer](https://github.com/mganss/HtmlSanitizer).  The policy resembles an email client:

* Scripts, event handler attributes, `javascript:` URLs, and embedded content (`iframe`, `object`, `embed`, `video`, `audio`, `svg`, `form` elements, and so on) are removed.
* The `class` and `id` attributes are removed, so a message cannot borrow the web interface's own styling.
* Inline `style` attributes are kept, but only for a whitelist of CSS properties, and no CSS value may reference a URL.
* Links are kept.  They open in a new tab and are given `rel="noopener noreferrer nofollow"`.
* **Images are the only resource the browser is allowed to fetch**, and only from origins you have whitelisted.  Loading an image reveals your IP address (and the fact that you read the event) to whoever runs the server hosting it, so the whitelist is empty by default and blocked images are replaced with a placeholder.

Configure the whitelist under Admin > Settings > `htmlMessageImageOriginWhitelist`.  Write one regular expression per line; empty lines are ignored.  Each expression must match an entire **origin** -- a URL reduced to its scheme, host, and non-default port -- so `https://example\.com` matches `https://example.com/logo.png` but not `http://example.com/logo.png` and not `https://cdn.example.com/logo.png`.  Changes take effect immediately, including for events that were submitted earlier.

Images can also be embedded directly in the message as base64 `data:` URIs, which never cause the browser to contact anything.  This is allowed by default (`htmlMessageAllowDataUriImages`); SVG is never allowed in a data URI because an SVG document can contain script.

Wherever markup can't be rendered -- the event list, the title bar of the event details pane -- an HTML message is shown as plain text with the markup stripped.

Filter conditions on `Message` match an HTML message's text with the markup removed (right-click the MESSAGE heading of an event to see that text).  Advanced Search and the MCP search tools match the raw HTML source instead, so a `Message` condition can match differently there.

## Your First Project

### Create a Project

From the Admin > Projects page of the web interface, click "Add Project".  Choose the name wisely; if you decide to rename the project later you'll need to manually rename it in the configuration file and also rename the project's database file to match.

![screenshot](https://i.imgur.com/orxxMl0.png)

Once you've added a project, you may copy its Submission URL into your .NET application and feed it into the `ErrorClient` class constructor.

If you click your project in the Projects table, a dialog appears with options.

![screenshot](https://i.imgur.com/lIPc8PR.png)

* **Replace Submission Key** generates a new submission key, invalidating the old one in case you accidentally leak it.
* **Copy Submission URL** copies the submission URL to the clipboard.
* **Max Event Age**, if greater than 0, sets the number of days before events are automatically deleted to save space.

### Add User Permission

For each user that needs to access this project, edit that user and add the project to their list of allowed projects.

### View the Events

The Client homepage provides a list of projects.  Click your project to open the Project Display.  This interface is designed to resemble an IMAP email inbox, where instead of emails you have events submitted by your `ErrorClient`.  Every user sees the same events and the same folder structure, but every user has their own read/unread state.

If multiple users are accessing the service at the same time, it is best to choose one user to design the folder structure and do most event management.  There is currently no event stream to notify the browser client of changes made by another user, so if you have other users working simultaneously in your project, you may need to refresh the page periodically to see what they did.  It is also necesary to refresh the page in order to receive new events.

#### Folder Management
You can create a tree of folders into which events can be organized.  Get started by right-clicking the root folder and choosing "New Folder".  Once you have a few folders, you can also drag and drop individual folders to move them.

#### Event Management
Events are mainly meant to be moved into different folders automatically by Filters.  Click the "Edit Filters" button in the toolbar to manage filters.  You can also manually move events by dragging and dropping or by using the context menu (right-click an event).

Search functionality is also available in the toolbar.  The basic search box does a case-insensitive "Contains" search on most of the visible Event fields and Tag values.  Alternatively you can click the Advanced Search button to specify a set of conditions for a more precise search.

Tips:  
* Using the SHIFT and/or CTRL keys, you can select multiple events.
* If an event list item is focused, Arrow Up and Down keys will select the previous / next event.
* CTRL + A to select all events
* CTRL + Z to undo an operation where you manually moved something.
* CTRL + SHIFT + Z or CTRL + Y to redo an operation you undid.

## AI Agents (MCP)

ErrorTracker has a built-in [Model Context Protocol](https://modelcontextprotocol.io/) (MCP) server, so AI agents such as Claude Code, OpenAI Codex, VS Code Copilot, Cursor and Gemini CLI can search and summarize events, and read, preview, create and run filters.  There is nothing to install: agents connect to `https://your-server/mcp` with a personal API token.

### Enabling it

1. Admin > Settings: check `mcpEnabled`, set `publicBaseUrl` to the address people use for the web interface (so agents can give you clickable links to events), and save.
2. Admin > MCP: review the **redaction** rules.  Event data is sent to the AI provider.  By default, values of `Cookie`, `Set-Cookie`, `Authorization` and API-key headers (in both `Name: value` and IIS `HTTP_NAME:value` form), password/secret/token fields, and bearer tokens are replaced with `[REDACTED]`.  You can also list **hidden tag keys**, which are never sent at all.  The Admin > MCP page also lists every token and has an audit log of every tool call.
3. Each user creates their own token on the client home page: **API Tokens (for AI agents)**.  The token is shown once, along with ready-to-paste configuration for the clients below.

Tokens act as their user and can never do more than that user can do right now.  They can also be limited to some projects, and they have **scopes**:

| Scope | Allows |
|---|---|
| `events:read` (default) | Listing projects and folders, searching events, event details, statistics, reading and previewing filters, and marking events read/unread for the token's own user. |
| `events:write` | Moving events to other folders and changing their color, which every user sees (needs write access to the project). |
| `filters:write` | Creating, changing and deleting filters (needs write access to the project). |
| `filters:run` | Running filters against existing events (needs write access).  Filters with a `Delete` action only run if the agent passes `allowDelete`. |
| `sensitive:read` | Bypasses redaction.  Only an administrator can grant it. |

The endpoint only accepts HTTPS, except from the server itself (loopback).  Agents see these tools: `list_projects`, `list_folders`, `search_events`, `get_events`, `event_stats`, `set_read_state`, `move_events`, `set_events_color`, `list_filters`, `get_filter`, `preview_filter`, `create_filter`, `update_filter`, `delete_filter`, `run_filters` and `get_job`, minus any that the token's scopes don't allow.  `preview_filter` can evaluate a filter on its own, or in "pipeline" mode, run all enabled filters with and without it and report what would change.  Agents cannot delete events except by running a filter with a `Delete` action.  Filters created or changed by an agent show "Last Modified By: *user* (via token "*name*")" in the filter editor.

### Client setup

Replace `https://errors.example.com/` with your server's address and `etk_…` with your token.

**Claude Code**
```
claude mcp add --transport http errortracker https://errors.example.com/mcp --header "Authorization: Bearer etk_…"
```

**VS Code (Copilot)**, in `.vscode/mcp.json` (VS Code asks for the token and stores it securely):
```json
{
  "servers": { "errortracker": { "type": "http", "url": "https://errors.example.com/mcp", "headers": { "Authorization": "Bearer ${input:et-token}" } } },
  "inputs": [ { "type": "promptString", "id": "et-token", "description": "ErrorTracker token", "password": true } ]
}
```

**Cursor**, in `~/.cursor/mcp.json`:
```json
{ "mcpServers": { "errortracker": { "url": "https://errors.example.com/mcp", "headers": { "Authorization": "Bearer etk_…" } } } }
```

**OpenAI Codex CLI**, in `~/.codex/config.toml`, with the token in the `ERRORTRACKER_TOKEN` environment variable:
```toml
[mcp_servers.errortracker]
url = "https://errors.example.com/mcp"
bearer_token_env_var = "ERRORTRACKER_TOKEN"
```

**Gemini CLI**, in `~/.gemini/settings.json`:
```json
{ "mcpServers": { "errortracker": { "httpUrl": "https://errors.example.com/mcp", "headers": { "Authorization": "Bearer etk_…" } } } }
```

**Clients that only support stdio** can use a generic bridge:
```
npx mcp-remote https://errors.example.com/mcp --header "Authorization: Bearer etk_…"
```

To try the endpoint by hand, run the MCP Inspector (`npx @modelcontextprotocol/inspector`), choose the "Streamable HTTP" transport, enter the `/mcp` URL, and add an `Authorization` header with value `Bearer etk_…`.

Notes:
* Assistants configured on a website (for example connectors on claude.ai or chatgpt.com) connect **from the vendor's cloud**, so your server would have to be reachable from the internet, and they generally expect OAuth sign-in, which ErrorTracker does not support yet.  Use a locally running client instead.
* The endpoint implements MCP protocol revision 2026-07-28 and the earlier revisions 2025-11-25, 2025-06-18 and 2025-03-26.  It is stateless: no sessions, no server-sent events.
* Event content comes from your applications and their users.  The server tells agents to treat it as untrusted data, but an agent can still be misled by text in an event, so keep tokens read-only unless you need more, and review what agents propose before letting them change filters.

## Building From Source

This project was built with Visual Studio 2019 Community Edition and node.js v12.14.1.  You will also need to download my utility library, [bp2008/BPUtil](https://github.com/bp2008/BPUtil), and repair the dependency in the ErrorTrackerServer project.  BPUtil is updated separately and may sometimes be slightly incompatible. Sorry about that.
