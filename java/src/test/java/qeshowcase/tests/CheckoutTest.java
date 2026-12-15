package qeshowcase.tests;

import org.junit.jupiter.api.Tag;
import org.junit.jupiter.api.Test;
import qeshowcase.pages.CheckoutPage;
import qeshowcase.pages.InventoryPage;
import qeshowcase.pages.LoginPage;

import static org.junit.jupiter.api.Assertions.assertEquals;

class CheckoutTest extends BaseTest {

    @Test
    @Tag("smoke")
    void checkout_completesOrder() {
        LoginPage login = new LoginPage(driver);
        login.open(BASE_URL);
        login.login("standard_user", PASSWORD);

        InventoryPage inventory = new InventoryPage(driver);
        inventory.addToCart("sauce-labs-backpack");
        assertEquals("1", inventory.cartCount());

        CheckoutPage checkout = new CheckoutPage(driver);
        checkout.openCart();
        checkout.startCheckout();
        checkout.enterDetails("Ahmed", "Test", "4110");
        checkout.finish();

        assertEquals("Thank you for your order!", checkout.completeHeader());
    }
}
