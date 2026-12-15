package qeshowcase.tests;

import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.openqa.selenium.WebDriver;
import org.openqa.selenium.chrome.ChromeDriver;
import org.openqa.selenium.chrome.ChromeOptions;

// JUnit 5 equivalent of the C# BaseTest. Selenium Manager downloads the right driver automatically.
public abstract class BaseTest {
    protected WebDriver driver;
    protected static final String BASE_URL =
            System.getenv().getOrDefault("BASE_URL", "https://www.saucedemo.com/");
    protected static final String PASSWORD =
            System.getenv().getOrDefault("TEST_PASSWORD", "secret_sauce"); // public demo password

    @BeforeEach
    void startBrowser() {
        ChromeOptions options = new ChromeOptions();
        if (!"1".equals(System.getenv("HEADED"))) options.addArguments("--headless=new");
        options.addArguments("--window-size=1280,900");
        driver = new ChromeDriver(options);
    }

    @AfterEach
    void stopBrowser() {
        if (driver != null) driver.quit();
    }
}
