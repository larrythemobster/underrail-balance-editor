# Fishing timing controls

The Gameplay page offers two optional fishing settings, measured in
seconds. Defaults preserve the native game behavior.

- Time between bite checks: original average 5 seconds; 1–30.
- Time to reel in a fish: original average 4 seconds; 1–60.

The exact-build patch verifies and changes the single native timer
constant in each method (ag4.h, ag4.g), preserving their randomized
ranges, respectively 75–125% and 80–120% of the configured average.
Fish eligibility, selection, catch conditions, item rewards and
existing serialized timer state remain native. This does not guarantee
a bite or a successful catch.

Test configuration: fishingWaitSeconds=2, fishingReelSeconds=12.
The fishing verifier compared 128 native calls per timer per profile,
with baseline, custom and reset all passing (768 calls total).
Actual in-world fishing interaction has not yet been tested.

    ./tests/engine-test.ps1 fishing -ReportPath fishing.json
    ./tests/verify-engine-fishing.ps1 -Vanilla baseline.json -Modified custom.json -Restored restored.json
