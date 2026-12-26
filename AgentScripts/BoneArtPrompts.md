# Bone damage artwork

Generated with the built-in ImageGen tool. Imported assets: `Assets/Resources/BoneDamage/`.

Each anatomy sheet is a 2 x 2 atlas: intact, cracked, snapped, shattered, read left to right and top to bottom. Left/right limb close-ups share the appropriate anatomy sheet and are mirrored in the HUD. `Skeleton.png` is the whole-body results map. Damage masks are normalized top-left rectangles in BowlingHud.

## Shared sheet prompt

Use case: stylized-concept. Create ONE production game animation sprite sheet, 1024x1024 square, transparent background. Exactly 2 columns by 2 rows of equally sized 512x512 cells. Each of the four cells contains the SAME anatomical object with EXACTLY the same scale, position, orientation, camera, lighting; centered at each cell center, object fits in inner 80 percent of cell. Top-left intact; top-right cracked with one sharp amber-highlighted fracture; bottom-left snapped into two jagged pieces separated slightly with 4 small ivory chips; bottom-right shattered into recognizable chunky pieces with 7 small chips, still within same bounds. No cell borders, no backgrounds, no ground shadows outside object, NO text, NO letters, NO labels, NO icons, NO circular panels. All unused pixels genuinely transparent.
Style: chunky low-poly 3D anatomy, believable recognizable bone geometry with crisp broad polygon facets, warm ivory bone, soft slate gray underside shadows, subdued golden amber inside fracture only. No gore. Match Crashout's rendered 3D dockyard game and graphite/amber HUD palette shown in reference; replace the crude white stick-figure art from screenshot with premium faceted bone props. Orthographic front view with slight depth visible, lit from upper left. Not flat vector, not neon, not plastic shiny, not photoreal medical scan. 

## Subject prompts

### Spine

Create one transparent production game animation sprite sheet for a human SPINE, matching the warm ivory low-poly 3D bone artwork in the reference exactly: broad polygon facets, slate-gray underside, amber inside fractures. Exactly 2x2 equal square cells in a square 1024x1024 image. Top-left intact; top-right cracked; bottom-left snapped into two sections with a few ivory chips; bottom-right shattered into several recognizable sections with more chips. Each cell contains ONLY an upright human spinal column, distinct stacked vertebrae from neck to lumbar, gently curved, no skull, no rib cage, no pelvis, no limbs. Each frame centered at its cell center with same camera, scale, position and direction. The spine occupies 76 percent of each cell height and fits comfortably within cell with margins; shards remain within the cell. Slight 3/4 frontal view so each vertebra has recognizable projections and depth. Cracked frame shows a sharp amber fracture around a middle vertebra. Snapped/shattered frames visibly separate there. No background, no glow, no ground shadows, no labels, no text, no borders, no watermark, no gore. Genuine transparent alpha outside actual bones and chips. This is Crashout's new spine-specific fracture animation; the existing reference skull sheet only guides style and the four-frame layout.

### Skull

An adult human SKULL including cranium, distinct deep eye sockets, nasal aperture, cheekbones, upper and lower jaw with teeth. Frontal view. Only one skull per cell; no neck or other bones.

### Ribs

A human RIB CAGE with sternum, paired curved ribs and central spine, a recognizable rounded thoracic cage. Frontal view. Exclude skull, arms, pelvis. Bone cage occupies 70 percent cell width and 78 percent height.

### Pelvis

A human PELVIS, both iliac wings, sacrum and two large obturator openings; broad butterfly-like pelvic ring. Frontal view. Exclude spine, femurs or other anatomy.

### Humerus

A human HUMERUS upper arm bone: rounded proximal shoulder head with tubercles, gently tapered shaft, distinct double-lobed distal elbow condyles. Upright vertical, shoulder at top elbow at bottom. Single humerus per cell.

### Forearm

The human FOREARM: anatomically distinct RADIUS AND ULNA pair, side by side, prominent hooked olecranon at elbow at top, tapering ulna and broader radius wrist end at bottom. Upright vertical; TWO parallel bones per cell as one forearm assembly. No hand.

### Femur

A human FEMUR thigh bone: distinctive angled neck and large spherical head projecting inward, greater trochanter, thick long shaft and broad paired knee condyles. Upright vertical, hip at top knee at bottom. Single femur per cell; NOT a generic dog-bone.

### Shin

The human lower leg TIBIA AND FIBULA pair: thick angular tibia with broad tibial plateau at knee top, slender parallel fibula along outside, ankle malleoli at bottom. Upright vertical; TWO unequal parallel bones per cell as one shin assembly. No foot.

## Skeleton prompt

Use case: stylized-concept. Production game UI asset: ONE complete adult human skeleton, front view in a relaxed symmetric anatomical standing pose with arms angled slightly away from torso, palms facing viewer, both hands with fingers and both feet clearly visible. Entire skeleton fits comfortably in portrait image with 7 percent transparent margin on all sides. Genuinely transparent background, no ground or shadows outside skeleton. Anatomical readable skull with eye sockets and teeth, collar bones, rib cage with sternum and spine, pelvis with holes, humerus, radius/ulna, hands, femurs, tibia/fibula, feet. Rounded believable bone structures built from broad low-poly facets, subtle three dimensional depth, warm ivory material and cool slate-gray underside shadows, soft upper-left light. Same stylized 3D game prop quality as Crashout's dockyard game shown in reference, muted ivory graphite amber palette. This replaces the flat white stick-figure skeleton from the screenshot. No clothing, no skin, no gore, no fractures yet, no colored bones, no diagrams, no text, no labels, no watermark, no frames, no background. Strong clean silhouette readable at 220 pixels tall. Keep limbs distinct from ribs, pelvis and one another, preserve modest gaps in silhouette around elbows, wrists, knees and ankles. Target 1024x1536 portrait.

## Skeleton cutout refinement

Edit target: this skeleton PNG. Remove ALL the surrounding hazy golden glow, all smoke, all gradients, every background pixel. Make everywhere outside the actual ivory skeleton silhouette fully transparent alpha zero, including spaces inside ribs, between limbs, fingers and pelvis holes. Preserve EXACTLY the skeleton geometry, position, scale, lighting, ivory colors, facets and every actual bone. Do not alter the bones. No aura, no glow, no vignette, no environment, no floor, no shadow cast on background. The final is a clean game sprite cutout with crisp antialiased edges and genuine full transparency.

