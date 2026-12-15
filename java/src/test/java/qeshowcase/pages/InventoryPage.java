package qeshowcase.pages;

import org.openqa.selenium.By;
import org.openqa.selenium.WebDriver;
import org.openqa.selenium.support.ui.ExpectedConditions;
import org.openqa.selenium.support.ui.WebDriverWait;

import java.time.Duration;

public class InventoryPage {
    private final WebDriver driver;
    private final WebDriverWait wait;

    private final By title = By.cssSelector("[data-test=title]");
    private final By cartBadge = By.cssSelector("[data-test=shopping-cart-badge]");

    public InventoryPage(WebDriver driver) {
        this.driver = driver;
        this.wait = new WebDriverWait(driver, Duration.ofSeconds(10));
    }

    public String title() {
        return wait.until(ExpectedConditions.visibilityOfElementLocated(title)).getText();
    }

    public void addToCart(String productSlug) {
        // Wait until clickable: straight after login the page may still be loading.
        // (Playwright auto-waits; Selenium needs this explicitly. First version failed without it.)
        wait.until(ExpectedConditions.elementToBeClickable(
                By.cssSelector("[data-test=add-to-cart-" + productSlug + "]"))).click();
    }

    public String cartCount() {
        return wait.until(ExpectedConditions.visibilityOfElementLocated(cartBadge)).getText();
    }
}
