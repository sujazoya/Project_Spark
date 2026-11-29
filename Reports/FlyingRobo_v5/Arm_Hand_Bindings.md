# Arm and hand bindings

The binding uses the exact `Wrist_L` and `Wrist_R` on the first original `SparkProCharacter` model rig. Visual shoulder placement is calibrated from the original shoulder span. Each arm follows its native shoulder and elbow. The visual wrist tracks the native hand orientation, and the visual pinch follows the native grasp location. Each side uses its own native grip closure.

Visual updates run after the existing arm solve. The native grip bridge, collision shapes and player Wire Tool continue to decide whether contact and attachment succeed. The generated model adds no physical colliders.

The Level 1 fixture observed all three original-hand registrations. The visual pinch locator matched the native grip to the four decimal places logged at attachment. The original arm returned to rest after wiring.
