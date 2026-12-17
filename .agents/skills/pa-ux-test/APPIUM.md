# Mobile: Appium

Package: `Appium.WebDriver`. The tests need a running Appium server with the platform driver installed (`uiautomator2` for Android, `xcuitest` for iOS) and an emulator, simulator or device. Tag them for that lane.

## Launch against the stub

Build the app with its backend base address configurable, and point it at the stub on the host. An Android emulator reaches the host's loopback as `10.0.2.2`, and the iOS simulator shares the host's `localhost`. A physical device needs the host's LAN address, plus a network security config that allows cleartext HTTP to it in debug builds.

```csharp
var options = new AppiumOptions
{
    PlatformName = "Android",
    AutomationName = AutomationName.AndroidUIAutomator2,
    App = apkPath,
};
options.AddAdditionalAppiumOption("appium:language", "en");
options.AddAdditionalAppiumOption("appium:locale", "US");
options.AddAdditionalAppiumOption("appium:optionalIntentArguments", $"--es backend {stubAddress}");
using var driver = new AndroidDriver(new Uri("http://127.0.0.1:4723/"), options);
```

## Pin the device

Use one emulator or simulator profile for baselines: a fixed model, OS version, resolution, density, font scale and light theme. Turn off system animations (Android developer options: window, transition and animator scales to 0). Status-bar time and battery change every run, so capture the app's content element rather than the full screen.

## Drive and assert

Find elements by accessibility ID: `contentDescription` / `testTag` on Android, `accessibilityIdentifier` on iOS. Wait explicitly:

```csharp
driver.FindElement(MobileBy.AccessibilityId("DiscountCode")).SendKeys("SAVE10");
driver.FindElement(MobileBy.AccessibilityId("ApplyDiscount")).Click();

var line = new WebDriverWait(driver, TimeSpan.FromSeconds(10))
    .Until(d => d.FindElement(MobileBy.AccessibilityId("DiscountLine")));
Assert.Equal("−$10.00", line.Text);
```

## Capture

```csharp
var summary = driver.FindElement(MobileBy.AccessibilityId("OrderSummary"));
((ITakesScreenshot)summary).GetScreenshot().SaveAsFile(capturePath);
MatchBaseline(capturePath);
```

Hide the soft keyboard (`driver.HideKeyboard()`) before capturing a screen that had text input.
