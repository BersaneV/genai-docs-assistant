# Incident Response Playbook

An incident is an unplanned event that degrades a service. A clear playbook helps people act calmly and consistently, because stressed teams improvise badly.

## Roles

The incident commander coordinates the response and makes decisions; they do not debug. The operations lead investigates and applies fixes. The communications lead keeps stakeholders and customers informed at regular intervals, for example every thirty minutes, even when the update is that the investigation continues.

## Severity levels

Severity describes customer impact, not technical complexity. A severity one incident means a critical function is unavailable for many users and requires an immediate response at any hour. Severity two means a major feature is degraded or a workaround exists. Severity three covers minor issues that can wait for working hours. Classify quickly and raise the level if new information appears.

## Mitigate first, diagnose later

The first goal is to stop the customer impact, not to find the root cause. Rolling back the latest deployment, disabling a feature flag or shifting traffic away from a failing region are typical mitigations. Investigation of the underlying cause continues after the service is stable.

## Blameless postmortems

After a significant incident the team writes a postmortem that describes the timeline, the impact, the contributing factors and the follow-up actions with owners and due dates. The document focuses on systems and processes rather than individuals, because blaming people makes them hide information in the next incident. Action items that are never completed make the postmortem worthless, so they are tracked like any other work.
