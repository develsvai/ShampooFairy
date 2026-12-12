# 샴푸의 요정 · 바이러스 소품

소품 PNG 16장, 액션 원화 2장, 방향별 원본 시트 4장과 애니메이션 시트 2장이 들어 있다. `index.html`에서 방망이와 슬라임 폭탄을 돌려 보고 두 가지 효과를 재생할 수 있다. 왼쪽과 오른쪽은 화면을 기준으로 정했다.

- `Bat/`의 방망이는 360 × 744 픽셀이다. 손잡이 중앙을 각 이미지의 가로 중심에 맞췄다.
- `SlimeBomb/`의 슬라임 폭탄은 480 × 620 픽셀이다. 둥근 몸통 중앙을 각 이미지의 가로 중심에 맞췄다.
- `FX/Mud.png`는 배트가 바닥에 닿을 때 퍼지는 진흙이고 `FX/Pop.png`는 슬라임 폭탄이 터지는 순간의 섬광이다.
- `FX/MudSheet.png`와 `FX/PopSheet.png`는 게임에서 쓰는 4열 2행 투명 시트다. 위쪽 왼쪽부터 오른쪽으로 읽고 아래 행으로 이어서 총 8장을 0.53초 동안 재생한다. 미리보기에서 **느리게 보기**를 누르면 4배 느리게 재생하며 슬라이더로 한 장씩 선택할 수 있다.
- 진흙은 한 칸이 512 × 384픽셀이며 바닥의 기준점은 가로 중앙, 아래에서 48픽셀이다. 파열은 512 × 512픽셀로 칸 중앙에 기준점을 둔다. Unity의 `Resources/VirusFX/Mud.png`와 `Pop.png`가 각각 이 시트와 같다.
- `VirusActions.mp4`는 Unity에서 촬영한 8초 영상이다. 약 4.3초부터 요정이 보는 바이러스의 모습으로 전환된다. 영상에는 게임에서 쓰는 효과음을 각 동작에 맞춰 넣었다.
- `Sheets/`의 원화에서 각 방향을 그대로 추출했다. `directions.json`에 원본 좌측 상단을 기준으로 사각형 위치와 크기를 기록했다.

| 번호 | 바라보는 방향 |
|---|---|
| 00 | 정면 |
| 01 | 오른쪽 앞 |
| 02 | 오른쪽 |
| 03 | 오른쪽 뒤 |
| 04 | 뒷면 |
| 05 | 왼쪽 뒤 |
| 06 | 왼쪽 |
| 07 | 왼쪽 앞 |

## 원화 제작

내장 imagegen으로 제작했다. 배트는 이전 정면과 좌우, 뒷면 시트에서 얼굴을 지우고 몸통과 손잡이를 줄인 다음 그 결과를 대각선 시트의 참고 자료로 썼다. 폭탄 여덟 방향은 이전과 같다. 진흙은 `ShampooFairy/Assets/MVP/Resources/HomeCast/Virus.png`의 선과 음영을, 폭발 효과는 기존 슬라임 폭탄 시트의 색과 별을 참고했다.

두 효과의 기존 원화를 각각 내장 imagegen의 참고 이미지로 사용했다. 각 그림을 확대하거나 축소하지 않고 투명 여백을 맞춰 같은 크기의 칸에 배치했다.

### MudSheet.png

```text
Use case: style-transfer. Create a production 2D game animation sprite sheet of EIGHT different sequential cel drawings of ONE cartoon mud splat. Use the attached mud splash as the exact character design and color model at peak. Same thick smooth dark aubergine outline, chocolate chestnut brown mud, warm caramel rim lights, deep plum shadows, glossy peach-pink glints, polished clean vector-like cel shading. Juicy, springy, chunky.
Very wide landscape transparent canvas, about 2.6:1. Arrange precisely FOUR columns by TWO rows, left to right on the top row, then left to right on the bottom row. Each of the eight invisible equal cells contains one complete drawing of JUST the mud. Use a fixed ground baseline 87% down each cell and the same centered contact point every time. Equal clear transparent gutters around EVERY drawing, even flying drops. Vary the silhouettes and size over time.
Top left: tiny squat compressed mound, about one third cell width. Top second: compact crown shoots upward, short prongs. Top third: taller, steep upward mud jets with big round tips, narrow waist. Top right: exuberant highest hooked splash like the reference, two unequal big curling jets and airborne beads.
Bottom left: splash breaks outward, fat lobes fly left and right, middle sinks, more detached globs in air. Bottom second: globs descending, low wide sideways splash, ripples. Bottom third: flattened spreading puddle with just two tiny secondary plips hitting the surface and two landing droplets. Bottom right: very thin wide irregular still mud puddle, glossy streak, no airborne drops.
Distinct animation KEYFRAMES of the same event, progressively rise then fall. No clones, no blur, no symbols, no bat, no people, no text, no numbers, no grid lines, no background, no shadows outside of the art. True transparent alpha PNG, clean bare spaces between all 8 cells, no clipping.
```

### PopSheet.png

```text
Use case: style-transfer. Draw an 8-frame animation SPRITE SHEET for a 2D game's magical purple slime POP. Use attached image as the precise style and peak pose reference. Same juicy rounded smoke curls, candy grape purple and glossy hot pink goo, dark aubergine ink outlines, yellow and white sharp sparkle starburst, white glints and crisp cel shading. Playful, punchy and readable.
One very wide 2:1 transparent canvas with exactly FOUR columns and TWO rows, eight equal invisible square cells. ONE self-contained cel per cell, each precisely centered in its own cell. Same scale and viewpoint across frames. Leave clear transparent gutters between each frame. Absolutely no overlaps. Read left-to-right, top row then bottom row. Draw a DISTINCT pose of the same bursting goo in each cell.
Top left: tiny white and yellow four-ray ignition spark with two little pink beads, 24% cell width. Top second: compact jagged yellow flash punches through a small purple puff, 54% cell width. Top third: giant sharp white-yellow starburst with hot pink and purple splash like reference. Top right: maximum expansion, large rolling purple cloud, thinner yellow streaks and long glossy pink lobes jet out, 88% width.
Bottom left: central flash extinguishes, fat purple curls part around a small opening, bright pink drops detach. Bottom second: open wreath of separated smaller purple puffs dispersing outwards with pink globs, fully clear center. Bottom third: puffs vanish leaving widely spaced smaller falling purple and pink beads and two glints, fully clear center. Bottom right: sparse remnant of just a few tiny fizzling droplets and one tiny golden twinkle.
Distinct changes of shape, size and negative space. No characters or objects, no faces, no lettering, no numbers or borders or grid lines, no shadows, no blur or glow. Genuine transparent alpha background. All eight separate drawings entirely visible within margins.
```

### Bat.png

```text
Use case: precise-object-edit. Edit the original cartoon game bat turnaround in the input image. Deliver a clean 4-view orthographic transparent sprite sheet. TWO IMPORTANT ART CHANGES for every angle: (1) Remove ALL eyes and brows, remove the little smile and face markings too, leaving smooth gleaming dark-purple lacquer, no face on the bat. Keep the small lavender paw print on the REAR barrel only. (2) Make each bat VERY NOTICEABLY SHORTER AND STUBBIER for its tiny round cat owner. Reduce the total length by roughly ONE THIRD while retaining the same thickness, from 3.4 times as tall as wide to only 2.3 times as tall as wide. Keep the iconic, tapered baseball bat silhouette, little wrapped grip, one thin yellow band, round knob. Big delicious bubblegum pink goo cap melting with asymmetrical round drips over deep glossy blackberry purple. No eyes, mouths, faces, characters, stars, extra motifs or added seams. Keep the reference's exact thick aubergine outlines and strong pink and lilac highlights, bright hard-edged polished cartoon cel artwork.
Extra wide 2:1 canvas, transparent alpha, a single horizontal row of EXACTLY FOUR large isolated upright bats with long axis vertical and handle at bottom. Same object, SAME compact 2.3:1 height to width in EVERY view, same scale, evenly spaced, centered at 12.5%, 37.5%, 62.5%, 87.5% of width. Leave fully clear gutters and top and bottom edges. Order left to right: FRONT (blank with lovely glints), LEFT PROFILE (no face and rotate the pink drips), REAR (only this one has the centered lavender paw print), RIGHT PROFILE (the reverse drip silhouette). Keep all four straight upright, no perspective. The pink slime drip positions vary visibly with rotation. No captions, grid, ground, shadows or floating particles. No cropping.
```

### Bat-Diagonal.png

```text
Use case: precise-object-edit. This is our approved model reference for a very SHORT and chubby faceless purple cartoon baseball bat. Produce only the 4 intermediate DIAGONAL angles rotating around its long axis. Copy EXACT silhouette and size, glossy ink lines, pink berry slime, purple color, grip and lacquer. Keep the same proportions: each bat is ONLY 2.15 times as tall as wide including the handle. Make a transparent wide 2:1 sprite sheet with one level row of exactly four parallel, upright compact stubby bats. Same size in all four views. Handles straight downward. Overall transparent padding 12 percent at top and 9 percent at bottom. Leave clear empty space between all four.
LAYOUT from left to right (strictly):
1. FRONT three-quarters facing to screen left: smooth glossy blank barrel with drips shifted toward left side. NO symbol or face.
2. Three-quarter REAR, one lavender PAW PRINT decal is clearly visible OFF-CENTER wrapped on the RIGHT third of this barrel.
3. Three-quarter REAR opposite angle, the same lavender PAW PRINT decal is visible OFF-CENTER on the LEFT third of this barrel.
4. FRONT three-quarters facing to screen right, smooth glossy blank barrel with pink drips shifted right. NO symbol or face.
Only the INNER TWO have light purple paw decals, these marks face inwards towards each other. Outer two are blank. Vary pink drips and glints as the prop turns. Keep perspective orthographic, the top perfectly level and handle straight. Same adorable original high-end cel painting. ABSOLUTELY NO EYES OR FACES, no detached drops, no text, no labels, transparent alpha, no ground or shadows.
```

### SlimeBomb.png

```text
Use case: stylized-concept. One precise, polished 2D animation model turnaround sheet of the SAME imaginary purple slime bomb pickup from the original Korean cartoon game Shampoo Fairy, for the plum-colored cat virus in the supplied style reference. Image 1 is the reference for its exact facial motif, colors, outlining and painting style only. Object only. Transparent background.
Square canvas, exactly FOUR full, isolated silhouettes in a tidy invisible TWO BY TWO equal grid, each centered in its own quadrant. Equal scale and baseline in each row, same orthographic camera height. Large, but stay inside 86% of each cell. Clear transparent gaps. No grid lines or words. VIEWS: top LEFT = straight FRONT showing both eyes and smile, top RIGHT = strict PROFILE facing RIGHT showing one yellow eye and the point of its smile on the RIGHT rim. Bottom LEFT = direct BACK showing a plain glossy dark plum surface, NO EYES, just a small lavender paw print. Bottom RIGHT = strict PROFILE facing LEFT, one yellow eye and the smile on the LEFT rim. The back of the item must have no face. Keep the design and proportions exactly the same across these four rotations, as a prop artist would.
Silhouette: charming fantasy arcade cartoon bomb icon, a single plump shiny dark-purple BALL with two small triangular cat ear nubs at 10 and 2 o'clock and a glossy bubblegum-pink slime cap dripping over its forehead, like the supplied original game art. A short chunky plum collar on top sprouts one very distinct swooping curled magical fuchsia wisp like the reference's floating goo forelock, ending in a lemon-yellow four-point twinkling star. This is its unmistakable cartoon fuse. Keep it whimsical and magical. No mechanical or realistic details. No extra body, arms or legs, no paws protruding, no puddle, no surrounding debris, no detached particles. Two lemon yellow half-closed eyes, naughty grin with ONE tiny white fang and pink tongue printed right on the front of the sphere, playful and cheeky.
Draw with exquisite hand-inked aubergine outlines like image 1, flowing curves, flat graphic cel shadows blending into magenta bounce light, lavender rim accents and clean white shiny reflections giving the round object beautiful volume. Rich polished 2D key art legible when small. No background, floor, shadows on the ground, borders, text, arrows, guides, labels, character holding the item or other objects. Genuine alpha cutout.
```

### SlimeBomb-Diagonal.png

```text
Use case: precise-object-edit. This is the master reference of an original cat slime bomb pickup for a cartoon fantasy game. Generate the matching IN-BETWEEN rotation sprite sheet of this exact prop. Redraw it at FOUR DIAGONAL THREE-QUARTER angles to fit BETWEEN the poses shown. Preserve perfectly its original spherical shape and purple color, short cat ears, dark raised collar, curled magenta goo forelock with exactly one yellow star at the tip, little pink goo drips, yellow eyes and grin, paw-print decal, thick curved outlines, and the original polished hand-drawn highlights and cel shadows. Same straight-on camera and scale. No new elements.
Maintain original image format, square sheet, 2x2 even grid of fully isolated objects on actual transparent background. EXACTLY FOUR sprites. Equal size, one centered per quadrant with a little transparent margin around each. No clipping or touching. Different views from the reference.
UPPER LEFT is 45 degrees to screen LEFT, smiling three-quarter FRONT, show both yellow eyes with far eye smaller, grin shifted to the left side, both ears at an angle.
UPPER RIGHT is 45 degrees to screen RIGHT, smiling three-quarter FRONT, both eyes and fang smile shifted to the right side, narrower far eye. The two top faces are looking away from each other toward the outside edges of the canvas.
LOWER LEFT is three-quarter REAR. One small lavender paw print as in the reference visible off center on RIGHT half of ball, left half plain round purple. NO eyes or mouth. Ears rotated accordingly.
LOWER RIGHT is the opposite three-quarter REAR, one lavender paw print visible off center on LEFT half of ball, right half plain glossy purple. NO eyes or mouth.
BOTH lower sprites are seen from behind at an angle. The lavender paw prints on these two back views face toward each other. The same fun star-tipped magic wisp on every object, no legs, no arms, no loose extras, perfectly smooth 2D design, no grid lines, guide marks, labels, text or cast shadows. True alpha transparency.
```

### Mud.png

```text
Use case: stylized-concept. Make ONE high-impact hand-painted game VFX sprite on a genuine transparent background: a thick heavy cartoon MUD SPLAT whipping out in a very wide low fan across the ground as it hits from above, viewed front-on from just above floor height. Exactly one cohesive large energetic splash. The attached image shows the existing game's art direction, use only its line quality, stylized curves and punchy contrast. No character, eyes, objects, weapon, text or graphic labels in the result! Isolated illustration of the mud splash ONLY.
Composition: broad landscape 2:1 silhouette, an emphatic low center of impact with a shallow oval muddy spreading pool below and a crown of chunky, bent fingers of sticky liquid curling and flinging out laterally to both sides. Asymmetric with one taller curling crest off center, several thick stretched fans and globs of different sizes, fewer small flying beads. Great rhythm and negative space, exaggerated wt and gravity. Make it really feel like wet heavy sloppy CHOCOLATE MUD with a dash of the virus's purple. Use a deep warm cocoa brown body, plum-brown shadows, caramel russet reflected-light edges, and a few small pale buttery pink highlights showing the glossy wetness. Strong clean dark eggplant ink outlines with tapered ends, bold 2D hand-drawn cel-painted planes, premium whimsical cartoon game effects animation keyframe. The ground plane UNDERNEATH must be entirely clear alpha. No rocks or dust, no scenery, no shadow rectangle, no spark explosion or sound-effect letters. Entire splash and flying mud beads must fit the frame, centered, transparent padding all around. Large recognizable shape at small scale.
```

### Pop.png

```text
Use case: stylized-concept. Draw ONE isolated spectacular cartoon goo-burst VFX sprite on a genuinely transparent background for the instant the pictured original purple magic slime ball pops. Use the reference as color and style inspiration only. Show only the BURST EFFECT at its most spectacular, not the intact object. No eyes, no cat, no faces or objects. A readable central warm buttery yellow and ivory comic-book star flash, punchy sharp asymmetric lightning tips immediately surrounded by a large, dynamic rounded cluster of fluffy magenta and purple billows with hot pink jelly splat lobes flung out radially in all directions. A few flying purple goo globs, curved plum streaks and three or four small yellow four point sparkles like the reference. A bit wider than high, tightly composed iconic silhouette with foreshortened puffs and curved spouts, large primary shapes and a few much smaller ones. Preserve room for a clean margin of clear transparent pixels along all edges. Gorgeous polished mischievous animation cel style with deep aubergine ink contours, clean lavender bounce light, luscious fuchsia and berry-purple shadows, crisp white specular gleams. Beautiful fluid hand-drawn shapes, exuberant squash-and-stretch action in a single keyframe. Make the graphic bright and easy to parse even at small game resolution. Just ONE foreground cutout, no second frame, no ground, no cast shadow, no object in the middle, no lettering, no words, no watermark. Square canvas.
```
