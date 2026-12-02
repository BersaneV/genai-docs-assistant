# Code Review Best Practices

A code review is a conversation between the author and the reviewer about a proposed change. Its goal is to catch defects early, spread knowledge across the team and keep the codebase consistent. It is not a place to judge people.

## Keep changes small

Small pull requests are reviewed faster and more carefully. A change of a few hundred lines can be understood in one sitting, while a change of several thousand lines is usually skimmed. Authors should split unrelated work into separate pull requests and describe in the title what the change does and why.

## What reviewers should look at

Reviewers should first check that the change solves the stated problem and that its tests demonstrate the behavior. Next they should look at the design: whether responsibilities are placed in the right module, whether names are clear and whether the change makes future work harder. Style issues that a formatter or linter can enforce should be automated instead of discussed by hand.

## How to give feedback

Comments should be specific, kind and actionable. Prefer questions such as "what happens when the list is empty?" over commands. Mark optional suggestions clearly, for example with the prefix "nit", so the author knows what blocks the merge. Reviewers should respond within one working day, because a waiting pull request slows the whole team.

## Author responsibilities

The author should review their own diff before asking for review, run the test suite locally and explain any risky decisions in the description. When a comment is unclear, the author should ask for clarification rather than guess. Disagreements that are not settled after two rounds of comments should move to a short call.
