# Battery Plug

**Keeps your laptop battery healthy by turning your Tapo P110 smart plug on and off for you.**

Connect your laptop charger to a Tapo smart plug, and Battery Plug does the rest. It turns the plug on when your battery gets low and off when it is charged enough.

<p align="center">
  <img src="docs/screenshots/status.png" width="420" alt="Status tab showing the battery at 64% and the plug on">
</p>

## Why it was made

Many of us leave our laptops plugged in all day. Staying at 100% for long periods wears a battery out faster, so over time it holds less charge.

Some laptops have a built-in charge limit, but many don't. The other option is to keep unplugging the charger yourself, which is easy to forget. Battery Plug does it for you, using a smart plug.

## What it can do

- **Charge automatically.** You choose when the plug turns on and off. It starts at 30% and 80%, and checks every 3 minutes.
- **Let you take over.** Turn off Automatic mode to switch the plug yourself.
- **Find your plug.** Click **Find** instead of looking up its address. If the address changes later, the app finds the plug again.
- **Warn you.** Get a notification if the plug can't be reached.
- **Show what happened.** The Activity Log lists every check and every time the plug was switched.
- **Stay out of the way.** It runs in the system tray, near the clock, and can start with Windows.
- **Match your style.** Use the light or dark theme, or let it follow Windows.

## Screenshots

| Settings | Activity Log |
| :---: | :---: |
| <img src="docs/screenshots/settings.png" width="400" alt="Settings tab with charging levels, plug details and app options"> | <img src="docs/screenshots/activity-log.png" width="400" alt="Activity Log tab with entries grouped by day"> |

| Dark theme | Light theme |
| :---: | :---: |
| <img src="docs/screenshots/status.png" width="400" alt="Status tab in the dark theme"> | <img src="docs/screenshots/status-light.png" width="400" alt="Status tab in the light theme"> |

## What you need

- A laptop with Windows 10 or 11 (64-bit)
- A **Tapo P110** smart plug, already set up in the Tapo app. Support for other Tapo plugs is planned.
- Your laptop and plug on the same home network
- The email and password of your Tapo account

## Install

1. Download **BatteryPlug.exe** from the [latest release](https://github.com/masterei/BatteryPlug/releases/latest).
2. Move it to a folder where it can stay, such as Documents.
3. Double-click it to open it. There is nothing else to install.

Windows may show a "Windows protected your PC" message because the app is new and not signed. If you downloaded it from the link above, click **More info**, then **Run anyway**.

## Set it up

1. Plug your laptop charger into the smart plug.
2. In Battery Plug, open the **Settings** tab and click **Find** to fill in the plug's IP address.
3. Enter your Tapo email and password.
4. Click **Test** to make sure it connects, then click **Save**.

That's it. To have it always running, turn on **Start with Windows** as well.

## Everyday use

Closing the window keeps the app running in the tray. Double-click the tray icon to open it again. If you can't see the icon, click the **^** arrow near the clock.

The icon's color tells you how things are:

| Color | Meaning |
| --- | --- |
| Green | The plug is on |
| Gray | The plug is off, or not checked yet |
| Red | The plug can't be reached |

To close the app completely, click **Quit** on the Status tab, or right-click the tray icon and choose **Quit**.

**Good to know:** Battery Plug only works while your laptop is awake and the app is running. If your laptop sleeps, shuts down or you quit the app, the plug stays the way it was, on or off.

## If something doesn't work

**Find doesn't see my plug.**
Check that the plug has power and that your laptop is on the same network, not a guest network or VPN. You can also type the IP address yourself. In the Tapo app, open the plug, tap the gear icon, then **Device Info**.

**Test fails, even with the right email and password.**
In the Tapo app, go to **Me > Third-Party Services** (or **Tapo Lab**) and turn on **Third-Party Compatibility** while the plug is online. Some people have reported that newer plug updates still block apps like this one, even with that setting on.

**The plug doesn't switch by itself.**
Make sure **Automatic mode** is on. Between your two battery levels, the app leaves the plug as it is.

**It says "No battery found".**
Windows doesn't see a battery on this PC, so automatic charging is off. You can still turn the plug on and off yourself.

**It stopped starting with Windows after I moved the app.**
Open it once from its new folder.

## Your privacy

Your settings and logs stay on your PC, and your password is stored encrypted. Battery Plug talks to your plug directly over your home network.

## For developers

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Download the source code and use `dotnet run` in its folder to start the app.

## License

Free to use under the [MIT License](LICENSE).

This is an unofficial app. It is not made or supported by TP-Link or Tapo.

---

<p align="center">
  <a href="https://github.com/masterei"><img src="docs/author.svg" width="320" alt="Made by Rei Junior"></a>
</p>

<p align="center">
  Copyright © 2026 Battery Plug
</p>
