# Changes from the original Lenovo Legion Toolkit

Compared with the upstream `master` this fork started from.

## Keyboard lighting (four-zone RGB)
- New effect: **Continuous Wave** (left and right), a looping gradient across the four zones that follows the preset's speed and colors.
- Six presets plus Off, up from four plus Off.
- Changes apply live, without an Apply button.
- **Templates**: save a preset's settings, apply them to any preset later, rename or delete them. Included in settings backup.

## Look and feel
- **Liquid Glass**: blurred, see-through main window with glass cards. Toggle in Settings > Appearance. Needs Windows 11 22H2 or later; off with transparency effects off or high contrast.
- Smoother mouse wheel scrolling.
- Small motion effects: stretching switches, gliding sidebar bar, growing menus, fading content, bouncing confirmation icon, dimmed window behind dialogs. Skipped when Windows animation effects are off.
- The background blur layer is only used when a blur is set, which makes drawing without hardware acceleration faster.

## Behavior
- **App updates are blocked**: no update checks or downloads, and the update settings are hidden.
- **Lenovo Hotkeys is turned off at every start** if it is running.

## Build
- `LLT.LibreHardwareMonitorLib` pinned to `1.0.12-pre.32`, because the newer prerelease breaks the build.
