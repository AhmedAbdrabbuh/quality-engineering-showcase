# AI-assisted testing

How I use AI tools to speed up test creation without lowering quality.

## Workflow
1. **Write the spec in plain English** (user story + acceptance criteria).
2. **Generate a draft** with an AI assistant, or let Playwright MCP explore the live page:
   Claude Desktop config (`claude_desktop_config.json`):
   ```json
   { "mcpServers": { "playwright": { "command": "npx", "args": ["@playwright/mcp@latest"] } } }
   ```
   Then ask: "Open saucedemo.com, log in as standard_user, sort Z to A, and write a Playwright C# NUnit test for it."
3. **Review against the checklist below.** The draft is a starting point, never the finished test.
4. **Run it 10 times** with `tools/flaky-detector.sh 10 "TestCategory=ai-assisted"` before merging.

## Review checklist (what AI drafts commonly get wrong)
- [ ] Hard-coded expected data that will break when data changes
- [ ] Fixed sleeps instead of web-first assertions
- [ ] Only checks part of the acceptance criteria
- [ ] Brittle selectors (CSS classes, XPath on layout) instead of `data-test` or roles
- [ ] Missing negative and edge cases
- [ ] Secrets or real customer data pasted into prompts or code
- [ ] Assertions that can never fail (always true)

## Example
`Tests/AiAssistedTests.cs`: the header comment lists the five things the review changed.

## Where AI helps most
- First drafts of repetitive UI journeys and page objects
- Generating varied test data and boundary values
- Summarising failure logs and traces
- Suggesting missing cases from a spec ("what edge cases am I missing?")

## Where a person stays in charge
- Deciding what is worth testing (risk)
- Judging whether a failure is a real bug
- Anything touching customer data or security
