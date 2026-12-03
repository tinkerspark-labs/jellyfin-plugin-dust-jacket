# Security policy

## Reporting a problem

Please **do not open a public issue** for a security problem.

Use GitHub's private reporting: open the **Security** tab of this repository and choose **Report a vulnerability**. If you do not see that
button, open an issue that says only that you have a security report (no details) and a private way to talk will be arranged.

Please include the plugin version, your Jellyfin version, what you did and what happened. **Do not include real library data, server
addresses or keys.** Made-up examples are best.

This is a one-person project, developed with AI assistance. Reports are answered as soon as possible, with no guaranteed time. A fixed
problem is released first and described publicly afterwards, crediting you if you wish.

## Supported versions

Only the latest release.

## What the plugin does

- It runs inside Jellyfin with the server's permissions, like every Jellyfin plugin.
- It reads the `metadata.json` file next to a book (files over 2 MB are ignored) and writes one file of its own,
  `dustjacket/credits.json` in Jellyfin's data folder.
- It contacts only the services set on its settings page (Audnexus, and Audible's catalogue if that is switched on). It sends a book's Audible
  id, or its title and author, and your region. It uses no accounts or keys and sends no usage data.
- Text from services and files is cleaned before it is stored (no angle brackets or control characters, limited length), and a service's
  answer is refused above 10 MB.
- Its statistics page and API are for administrators only.

## What counts

In scope: data from a service or a file that can harm the server, other users or their data; anything that leaks information; the
statistics page or API reachable by someone who is not an administrator; the release files and install list.

Out of scope: things that need administrator access the administrator already has (for example pointing the plugin at their own service
address); problems in Jellyfin, Audnexus or Audible themselves (please report those to them); Audible's terms of use.
