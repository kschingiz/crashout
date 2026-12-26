# Render target

## Match frame

Capture a landscape 16:9 gameplay frame immediately after the driver clears the ramp. Compare at phone size first. In the supplied reference the car sits low left, the airborne driver crosses the center, and the rack is visible ahead on the right against the warehouse opening. These are screen-space targets for this instant, not fixed offsets for the whole camera sequence.

| Landmark | Center as fraction of width, height (top-left origin) |
|---|---|
| Rear of car | 0.21, 0.80 |
| Ramp face | 0.43, 0.69 |
| Driver torso | 0.50, 0.34 |
| Pin group | 0.76, 0.30 |
| Driver shadow | 0.64, 0.80 |

For a review capture, begin behind and slightly to the right of the car, looking diagonally along the launch line. Start near 55° vertical FOV and adjust position until the car, driver and pins separate. Match their apparent sizes before fine-tuning FOV. Keep the camera steady enough to track the driver through ejection. Preserve the existing playable camera as the baseline.

## Light and materials

Use one warm daylight key from high camera-left and cool sky fill. Cast a distinct shadow of the airborne driver onto the concrete toward screen-right. Contact shadows under tires and pins keep them grounded. Keep the warehouse opening darker than the ivory pins. Limit dust to a short, low plume at the rear tires.

Use muted oxide red, aged ochre, dusty concrete gray, charcoal rubber and warm ivory. Reserve cleaner red for the pin stripes and flags. On Standard materials begin with metallic 0 and smoothness around 0.10–0.20 for concrete, 0.20–0.30 for old paint. Treat these values as starting points. Use broad diffuse shading, chipped paint and subtle roughness variation. Keep windows dark with a soft static tint. Inspect the project's DockyardCar shader and Dock reflection cubemap contribution if the body mirrors its surroundings. Keep the roadway dry. Avoid hard ink outlines, puddle reflections and glossy pins.

## Acceptance frame

Render a clean world pass and a HUD pass from the same instant. At half resolution, the viewer should be able to trace the launch from car to driver to head pin. The pin stripes should remain visible against the open bay, the driver shadow should indicate height, and HUD elements should clear the driver and rack. Compare to Reference/StuntBowling.png using the landmarks above.
