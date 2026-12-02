# Site Reliability Basics

Site reliability engineering applies software engineering practices to operations. The central idea is that reliability is a feature that must be measured and balanced against the speed of delivering new features.

## Service level indicators and objectives

A service level indicator, or SLI, is a measurement of some aspect of the service, such as the proportion of requests that succeed or the proportion served in under 300 milliseconds. A service level objective, or SLO, is a target for that indicator over a period, for example 99.9 percent of requests succeed over 30 days. A service level agreement is a contract with customers that defines consequences when an objective is missed; it is usually looser than the internal objective.

## Error budgets

The error budget is the amount of unreliability the SLO allows. An SLO of 99.9 percent over 30 days permits about 43 minutes of unavailability. While budget remains, the team can ship changes and run experiments. When the budget is exhausted, the team slows feature releases and invests in reliability until the service recovers.

## Reducing toil

Toil is manual, repetitive work that scales with the size of the service and brings no lasting value. Teams should measure how much of their time goes to toil and automate the largest sources first. A common guideline is to keep toil below half of the working time.

## Capacity and load

Capacity planning forecasts demand and provisions resources ahead of it. Load tests reveal the point where latency begins to rise sharply, and autoscaling rules should trigger well before that point. Graceful degradation, such as serving cached data when a dependency fails, keeps the most important functions available during partial outages.
