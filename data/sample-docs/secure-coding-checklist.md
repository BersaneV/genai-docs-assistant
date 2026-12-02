# Secure Coding Checklist

Security defects are cheaper to prevent while writing code than to fix after release. This checklist covers habits that remove the most common classes of vulnerabilities.

## Validate input at the boundary

Treat all external input as untrusted: request bodies, query strings, headers, files and messages from queues. Validate type, length and format on arrival, and reject what does not match. Use an allow list of accepted values rather than a block list of bad ones.

## Prevent injection

Never build database queries by concatenating strings; use parameterized queries so data cannot change the structure of the statement. Encode output for the context where it is rendered to prevent cross-site scripting. Avoid passing user input to operating system commands, and when it cannot be avoided, pass arguments as a list instead of a single shell string.

## Manage secrets properly

Secrets such as passwords, tokens and keys must never be committed to the repository or written to logs. Load them from a secrets manager or from the environment of the running service, rotate them regularly and give each service its own credentials with the minimum permissions required. This is the principle of least privilege.

## Authentication and authorization

Use proven libraries and standard protocols for authentication instead of writing custom schemes. Check authorization on the server for every request, because hiding a button in the interface protects nothing. Store passwords only as salted hashes created with a slow algorithm designed for passwords.

## Keep dependencies healthy

Third-party packages bring their own vulnerabilities. Scan dependencies automatically, update them on a regular schedule and remove packages that are no longer used. Pin versions so builds are reproducible.
