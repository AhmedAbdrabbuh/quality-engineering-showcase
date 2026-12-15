package qeshowcase.tests;

import org.junit.jupiter.api.Tag;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.CsvSource;
import qeshowcase.pages.InventoryPage;
import qeshowcase.pages.LoginPage;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

class LoginTest extends BaseTest {

    @Test
    @Tag("smoke")
    void validUser_seesProducts() {
        LoginPage login = new LoginPage(driver);
        login.open(BASE_URL);
        login.login("standard_user", PASSWORD);

        assertEquals("Products", new InventoryPage(driver).title());
    }

    // JUnit 5 version of NUnit's [TestCase]
    @ParameterizedTest(name = "{0} -> {2}")
    @CsvSource({
            "locked_out_user, secret_sauce, 'Sorry, this user has been locked out'",
            "standard_user, wrong, Username and password do not match"
    })
    @Tag("regression")
    void invalidLogin_showsError(String user, String pass, String expected) {
        LoginPage login = new LoginPage(driver);
        login.open(BASE_URL);
        login.login(user, pass);

        assertTrue(login.errorText().contains(expected),
                () -> "Expected error to contain: " + expected);
    }
}
