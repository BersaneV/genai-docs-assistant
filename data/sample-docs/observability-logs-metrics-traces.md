# Observability: Logs, Metrics and Traces

Observability is the ability to understand the internal state of a system from the data it emits. Three kinds of telemetry complement each other: logs, metrics and traces.

## Logs

Logs are timestamped records of discrete events. Structured logs, written as key-value pairs or JSON, can be filtered and aggregated by tools, unlike free text. Each entry should carry a severity level and a correlation identifier. Logs must never contain passwords, tokens or personal data, and high-volume debug logging should be switched off in production because it is expensive to store.

## Metrics

Metrics are numeric measurements aggregated over time, such as request rate, error rate and latency percentiles. They are cheap to store and ideal for dashboards and alerts. Percentiles such as the 95th and 99th describe the experience of the slowest requests, which averages hide. Beware of labels with unbounded values, such as a user identifier, because high cardinality makes a metrics system slow and costly.

## Traces

A trace follows a single request as it crosses services. It is made of spans, each representing a unit of work with a start time and a duration. Traces show where time is spent and which downstream call caused a failure. The trace identifier is propagated in request headers so that all services contribute to the same trace.

## Alerting

Alerts should signal symptoms that affect users, such as a high error rate, rather than every internal cause. Every alert needs a clear owner and a runbook that explains what to check first. Noisy alerts that nobody acts on train people to ignore them, so unhelpful alerts should be deleted or tuned.
