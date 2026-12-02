# Sci-fi menu cosmetics

**UI-FX1 · Source implemented · Awaiting owner validation**

`UI/SciFi/` owns the opt-in navy and cyan frames, buttons and sliders. `UIMasterConfig` still supplies the base palette and typography. This folder owns the visual presets, the editable effects resource, a shared canvas shader and the standalone showcase. The button and slider continue to use Godot's native input, focus, shortcuts, signals and values.

## Apply to an existing menu

Call the styling methods once after the menu creates its native controls and applies the existing factory styles. Pass a shared config only when the screen needs its own settings.

```csharp
SciFiUI.ApplyTheme(menuRoot); // Optional scoped menu typography and label colour.

SciFiUI.StyleButton(generateButton, SciFiButtonStyle.Primary);
SciFiUI.StyleButton(discardButton, SciFiButtonStyle.Danger, accent: new Color("#ff647c"));
SciFiUI.StyleSlider(forestCoverageSlider);
SciFiUI.AttachFrame(previewPanel, SciFiFrameStyle.Preview, showFill: false);
```

| API | Use |
| --- | --- |
| `ApplyTheme(root, config)` | Optionally applies a local theme to the menu root. It starts with a copy of the root's assigned theme when present. |
| `StyleButton(button, preset, accent, config)` | Applies native state styles and an optional soft edge overlay to an existing `Button`. |
| `UIButtonFactory.CreateSciFi(text, pressed, preset, accent, config)` | Creates and wires a factory button before applying sci-fi cosmetics. |
| `StyleSlider(slider, accent, config)` | Styles an existing `HSlider` or `VSlider`. The screen continues to own labels and numeric readouts. |
| `AttachFrame(host, preset, accent, config, showFill, extendGlow)` | Attaches or updates one frame just below the host's normal content. Returns the `SciFiFrame`. |

Accent and config are optional for every control. Use a local accent for a specific faction. Style a persistent visual selection with `Selected`. For an ordinary toggle, use the normal style and native `ToggleMode` and `ButtonPressed` so the selected presentation follows the toggle.

| Frames | Use |
| --- | --- |
| Window | Strongest halo and optional edge sweep for dialog shells. |
| Panel | General-purpose section frame. |
| Header | Smaller chamfer for a section title. |
| Preview | Strong halo and optional edge sweep for a map or image. |
| Card | Restrained outline for repeated cards. |
| Minimal | Small, quiet outline for compact areas. |

Button presets include **Primary**, **Secondary**, **Compact**, **Danger** and **Selected**. Compact reduces style-box padding. The layout still owns any explicitly set minimum size. Keyboard focus has a distinct native outline, and disabled buttons and grabbers use subdued colours.

## Inspector and config

Open `DefaultSciFiUIConfig.tres` in the Inspector. Add a `SciFiFrame` to an authored scene, set its layout bounds in a plain Control, put it before the content in scene draw order and choose its **Preset**, **Config**, **Accent Override**, **Show Fill** and **Extend Glow**. A transparent accent uses the config colour. Use `AttachFrame` on containers where the frame should stay outside the layout calculation.

| Inspector group | Settings |
| --- | --- |
| General | `EnableSciFiEffects`, `EnableShaderGlow`, and `EnableAnimatedHighlights` default on. `ReducedMotion` defaults off. `GlowIntensity` starts at 1 and `AnimationSpeed` starts at 0.24 sweeps per second. |
| Frames | Fill opacity, border colour and thickness, glow radius, corner chamfer, brighter corner segment length and brightness, and technical line intensity. |
| Buttons | Glow for normal, hover, pressed, focus and disabled states, inner highlight strength, and hover transition duration. |
| Sliders | Track thickness and colours, grabber dimensions, glow radius and intensity, and hover and drag brightness. |

Settings apply when a screen styles its controls. Reopen it after editing the default resource, or reapply the same API calls to refresh a live screen. Call `Refresh()` on a directly authored frame. Turning off the master switch and reapplying restores the original theme or button and slider overrides and hides the frame. Turning off shader glow preserves static frame and native control styles and removes the slider halo. Turning off animation or enabling reduced motion preserves static glow and removes moving edge sweeps and button glow transitions.

## Rendering and performance

`Shaders/FrameGlow.gdshader` draws both frame and button halos. `surface_size` and `halo_margin` map the effect to control dimensions. `chamfer`, `border`, `halo_radius`, `corner_length`, `corner_brightness`, and `marking` shape the edge. `accent`, `fill_color`, `glow`, `inner_light`, and `animation_speed` control the appearance. Both components share the shader and set their own material parameters. The shader uses an analytic edge with ordinary alpha blending. It requires no bloom, screen texture, or extra viewport.

Sliders use cached native grabber textures with the halo baked into their transparent margins. Godot positions the entire icon for horizontal, vertical and right-to-left sliders, including at the endpoints. Native textures reserve the halo's width even in static mode so the knob travel does not shift when effects are toggled. Godot draws the filled track with its native enabled style while an uneditable slider uses a muted grabber.

Styling is idempotent. Decorations live with their controls and styling responds to native redraws, resize, drag and visibility signals. Static controls do no per-frame C# work. Button tweens run only for a state transition and stop when hidden. Keep animated frames to prominent menu surfaces.

## Showcase and troubleshooting

Open `Demo/SciFiUIShowcase.tscn` and press **F6** in Godot .NET. Try Tab and arrow keys, drag both sliders to their ends, click the toggle and buttons, resize the window, then try the shader, animation and reduced-motion switches. The switches work on a private copy of the config.

- **Glow clips.** `ScrollContainer` and clipping ancestors intentionally cut off pixels outside their rects. Leave content padding for the halo, reduce `GlowRadius`, or use `extendGlow: false` for a frame that must stay in bounds.
- **Decoration obscures content.** Mount a frame on the surrounding panel rather than on the text or image control itself. Use `showFill: false` over an existing panel background. For a filled frame with visible chamfers, remove any opaque rectangular background behind it.
- **Mouse or keyboard interaction changes.** Keep manually placed frame controls on mouse filter Ignore and use the original controls for all signals and focus.
- **A style does not appear.** Apply it after local theme overrides are created. Use the shader toggle to compare the static fallback. Theme changes on a screen require that screen to rerun its style calls.
- **Resizing looks cramped.** The host owns content padding and sizing. Frame chamfers clamp on small controls, and slider minimum cross-axis size includes room for the halo.

## Instructions for future AI agents

Read this guide and inspect the target screen's existing setup. Reuse these APIs for glowing borders, buttons and sliders. Apply presets and accents to existing native controls. Keep screen-specific spacing, panel layout, labels and signal wiring in the owning menu. Put reusable effect changes here so future screens can share them.

## Shared typography

The shared `UI/UIMasterConfig.cs` / `UI/DefaultUIConfig.tres` text and heading defaults are 12 and 18 px (a small increase from 11 and 17 after the original compact pass). This affects shared front-end labels, factory buttons and scoped Sci-Fi themes; intentionally authored fixed font sizes elsewhere are not globally rewritten. The shared Sci-Fi button style also follows the common text size, restoring original overrides when disabled. Reopen menus after tuning. Layout-specific spacing and minimum sizes remain owned by each screen.

### Unit placement category strip

UNIT-PALETTE1 reuses UIButtonFactory compact toggle styles and one shared UnitPaletteFilter. Keep browsing categories independent of active card selection and mode eligibility; never rebuild the roster's 3D thumbnails on filter changes. Both editor and deployment use horizontal scrolling for narrow windows and preserve their existing controls.
