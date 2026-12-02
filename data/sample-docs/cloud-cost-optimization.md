# Cloud Cost Optimization

Cloud costs grow quietly unless someone owns them. Cost optimization is a continuous practice that combines visibility, accountability and engineering changes, not a one-time cleanup.

## Make costs visible

Tag every resource with the team, the environment and the product it belongs to. Without tags, the bill cannot be attributed and nobody feels responsible. Dashboards that show daily spend by tag and budgets with alerts at 80 and 100 percent of the monthly limit catch surprises early.

## Right-size resources

Many instances run at low utilization because they were sized for a peak that never came. Review CPU and memory metrics over several weeks and move to smaller instance types where the data allows. Turn off development and test environments outside working hours, since they often sit idle for two thirds of the week.

## Pick the right pricing model

On-demand capacity offers flexibility at the highest price. Commitments such as reserved capacity or savings plans trade a one or three year commitment for a significant discount and fit steady workloads. Spot or preemptible capacity is much cheaper but can be reclaimed at short notice, so it suits fault-tolerant batch jobs.

## Storage and data transfer

Object storage should use lifecycle rules that move rarely accessed data to cheaper tiers and delete expired data. Data transfer between regions and out to the internet is billed, so keep chatty services in the same region and use a content delivery network for public assets. Unattached disks and old snapshots are common sources of waste.
