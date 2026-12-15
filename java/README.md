# Selenium + Java version

The same tests as the C# Playwright suite, in Selenium 4 + JUnit 5, to compare the two.

## Run
```
brew install openjdk maven      # once
cd java
mvn test                         # all tests, headless
mvn test -Dgroups=smoke          # smoke only
HEADED=1 mvn test                # watch the browser
```
Chrome must be installed. Selenium Manager fetches the matching ChromeDriver itself.

## Playwright (C#) vs Selenium (Java)

| | Playwright | Selenium |
| --- | --- | --- |
| Waiting | Auto-waits on every action and assertion | Explicit `WebDriverWait` + `ExpectedConditions` |
| Assertions | Retrying web-first `Expect(...)` | One-shot JUnit asserts, so wait first |
| Browsers | Bundled, version-matched | Real installed browsers + drivers |
| Debugging | Trace viewer (DOM, network, screenshots) | Screenshots and logs you add yourself |
| Parallel | Built in | Via JUnit/Surefire config or Selenium Grid |
| Data-driven | NUnit `[TestCase]` | JUnit `@ParameterizedTest` + `@CsvSource` |
| Ecosystem | Newer, fast-growing | Mature, huge, Grid for scale |

Migration approach: keep the page-object structure, move one journey at a time, run both suites side by side until the new one is trusted, then retire the old one.
