# Continuous Integration and Delivery

Continuous integration means that every developer merges work into the main branch frequently, and each merge triggers an automated build and test run. Continuous delivery extends the idea: every change that passes the pipeline is ready to be released to production at any time. Continuous deployment goes one step further and releases automatically.

## A healthy pipeline

A pipeline should be fast, reliable and the single path to production. The usual stages are compile, unit tests, static analysis, integration tests, package creation and deployment to a staging environment. Fast checks run first so that developers get feedback in minutes. A pipeline that takes an hour encourages people to batch changes, which makes failures harder to diagnose.

## Trunk-based development

Short-lived branches that merge into the main branch at least daily reduce merge conflicts. Incomplete features are hidden behind feature flags so the code can be merged without being visible to users. Long-lived branches hide integration problems until late in the project.

## Deployment strategies

Blue-green deployment keeps two identical environments and switches traffic from the old one to the new one, which makes rollback a matter of switching back. A canary release sends a small percentage of traffic to the new version and watches the error rate before widening the rollout. Rolling updates replace instances gradually and are the default in most container orchestrators.

## Flaky tests

A test that sometimes fails without a code change erodes trust in the pipeline. Flaky tests should be quarantined, tracked and fixed quickly. Retrying a failing test until it passes hides the problem instead of solving it.
