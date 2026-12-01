# Unit Visual — Material Palette and Visual Roadmap

**VISUALPASS1 — source implemented for Tank Destroyer only; owner visual/FPS validation pending.**

Read [Unit Implementation Standard](UNIT_IMPLEMENTATION_STANDARD.md) and [Faction Visual Authoring Guide](../../VISUALS/authoring.md) alongside this document. This is a unit-specific visual roadmap, not approval to redesign other units or structures.

## Six-color palette

| Finish | Blue example / reference | Intended use |
| --- | --- | --- |
| Primary faction paint | #1F73FF | Main hull and large armor plates |
| Secondary faction paint | #19458C | Darker faction-derived armor plates |
| Dark charcoal | #11151A | Tracks, vents and dark mechanisms |
| Gunmetal | #414954 | Mechanical housings and chassis; current shared gunmetal base #1F2630 retained for compatibility |
| Exposed steel | #87929E | Existing barrel collars and exposed metal |
| Emissive accent | #88C9FF | Existing small faction-powered trim |

These swatches describe the intended visual hierarchy, not guaranteed screen colors. Existing shared lighting, baked face brightness and color-space conversion affect the result. Both faction paints and emissive trim derive from the shared faction palette (Blue, Red, Green, Yellow and custom factions); neutral finishes remain neutral.

## Vehicle color balance

Tanks and other armored military vehicles should be predominantly neutral gunmetal, exposed steel and charcoal, with faction color serving as an accent rather than the main body finish. As an art-direction heuristic, aim for roughly 60–70% neutral finishes, 25–35% combined primary/secondary faction paint and up to about 5% restrained emissive trim. Within the painted accents, primary faction paint should dominate over the smaller darker secondary accents. These are flexible visual targets, not measured surface coverage or shader weights. Keep prominent faction plates visible from above and the sides at normal isometric zoom. Infantry and other faction-dominant units retain their existing direction; do not recolor the roster without approval.

The Light Tank now has a neutral main hull and long track skirts, retaining its faction-painted front armor, forward skirt panels, turret roof and trim. The Tank Destroyer has a neutral lower hull, main casemate, broad upper deck and gun housing, with primary faction paint on its small top roof plate and forward skirt segments, secondary paint on the middle skirt segments, neutral rear skirt segments and small illuminated accents. Twin Rocket Launcher now uses a neutral upper hull and steel muzzle rims, keeping painted rear deck, shoulder caps and launcher collars. Prism Lance uses neutral upper hull and moving rail housings, keeping painted rear armor, feet, emitter housing and existing luminous rail strips. Both retain their canonical geometry and animation tags. The regular Tank is the reference for this metal-first distribution. Its six-finish palette remains intact; Light Tank retains its existing material classes.

## VISUALPASS1 — Tank Destroyer

- Apply the six finishes only to the existing `tank_destroyer` mesh: primary top roof and forward skirt plates, darker middle skirt plates, neutral casemate and broad deck, charcoal tracks/vents, gunmetal chassis and barrel, exposed steel collars and existing emissive strips.
- Broaden the low fixed casemate and hull shoulders, flatten the upper silhouette, and retain the long narrow-traverse cannon. Preserve the existing track centers and grounding, authored footprint, muzzle, traverse/recoil tags and gameplay definition.
- Use the existing cached single-surface mesh and MultiMesh batches. The unit UV material code uses fractional offsets .125 for charcoal or secondary paint and .25 for exposed steel, inside existing material bands. Existing integer masks and animation tags remain unchanged. No additional instance data or material per vehicle.
- Shared lit/unlit, preview and reinforcement shaders consume the same armor classification. Preserve white damage flashes, fractures and the standard charcoal wreck finish.
- Owner checks: compare Tank Destroyer versus regular Tank at normal zoom; inspect all factions, editor preview, muzzle alignment, recoil, wrecks and dense placements. No measured FPS claim.

## Future visual ideas — documented only

The following are **not implemented or authorized by VISUALPASS1**. Each requires separate approval and should be introduced incrementally on selected units.

- Angular two-tone armor panel patterns: deliberate geometric paint patterns across plates, beyond simple color assignment to existing panels.
- Subtle metallic bevel highlights: additional localized highlights to emphasize exposed edges.
- Recessed mechanical detailing: selective deeper vents, channels and mechanical gaps.
- Small white identification markings: readable unit/vehicle identifiers.
- Restrained yellow or orange hazard markings: localized functional warning accents.
- Subtle surface weathering and scratches: lightweight shared treatment, no per-unit texture generation.

Keep faction identity and silhouette readable at isometric battle zoom. Avoid per-unit nodes, extra draw calls, unique material instances, dynamic lights and unbounded detail. Do not migrate the entire roster until the owner approves the experiment.

## MELEE-SWIPE1 — Circle and Square body attack animation

The enhanced Circle and Square now add a whole-body visual yaw sweep on each existing accepted attack, independently of the original sword/hammer arm animation. Wind up 22.5° to one side, sweep 45° to the other side and smoothly return to the actual facing over the existing 0.32 s Circle / 0.40 s Square attack animation. An independent cosmetic xorshift stream chooses the direction per attack; it never consumes combat RNG. Existing enhanced mesh and attack animation switches gate this behavior. The renderer changes only the existing instance basis: no new shader data, mesh batches or gameplay turn, range, timing, damage, targeting or collision changes. Owner visual/FPS validation pending.
