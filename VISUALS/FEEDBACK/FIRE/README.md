# Battlefield fires

The shared fire renderer batches flames and warm ground halos. It advances with the battle clock at about 10 Hz and uses the muzzle smoke batch and expanding-lobe shader with a dedicated rising profile. Budgets are 32 wreck fires, 32 impact fires and 256 rising smoke puffs. Wreck and impact flames have independent allocations.

Enable **Burning Wreck** on a unit that leaves a blocking wreck. The Hexagon Siege Infantry burns for 20 battle seconds, with a fade over the final eight. A successful wreck creation starts the effect. Crushing the wreck extinguishes its flame and halo immediately while existing smoke dissipates. Smoke and glow can be turned off per unit.

Enable **Impact Fire** and **Cosmetic Crater** on an explosive projectile to use the shared impact effects. The Broadside warhead creates a five-second fire and a 25-second crater. Nearby hits can refresh the flame, and the crater shares the 128-mark terrain-aligned scorch batch. Painted water suppresses the configured ground effects. The glow, crater and flames are presentation effects and have no gameplay stats. Building husks can use the shared fire handle API when an authored building opts in.
