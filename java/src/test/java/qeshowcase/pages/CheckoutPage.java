package qeshowcase.pages;

import org.openqa.selenium.By;
import org.openqa.selenium.WebDriver;
import org.openqa.selenium.support.ui.ExpectedConditions;
import org.openqa.selenium.support.ui.WebDriverWait;

import java.time.Duration;

public class CheckoutPage {
    private final WebDriver driver;
    private final WebDriverWait wait;

    public CheckoutPage(WebDriver driver) {
        this.driver = driver;
        this.wait = new WebDriverWait(driver, Duration.ofSeconds(10));
    }

    private void click(String dataTest) {
        wait.until(ExpectedConditions.elementToBeClickable(By.cssSelector("[data-test=" + dataTest + "]"))).click();
    }

    public void openCart() { click("shopping-cart-link"); }
    public void startCheckout() { click("checkout"); }

    public void enterDetails(String first, String last, String postcode) {
        wait.until(ExpectedConditions.visibilityOfElementLocated(By.cssSelector("[data-test=firstName]"))).sendKeys(first);
        driver.findElement(By.cssSelector("[data-test=lastName]")).sendKeys(last);
        driver.findElement(By.cssSelector("[data-test=postalCode]")).sendKeys(postcode);
        click("continue");
    }

    public void finish() { click("finish"); }

    public String completeHeader() {
        return wait.until(ExpectedConditions.visibilityOfElementLocated(
                By.cssSelector("[data-test=complete-header]"))).getText();
    }
}
