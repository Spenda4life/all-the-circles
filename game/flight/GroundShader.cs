namespace AllTheCircles.Game
{
    /// <summary>
    /// The ground, the water, the trees and the sky as shaders. All of them share <see cref="Air"/>, so the land fades into the
    /// very colour the sky has at the horizon, and the drawn trees stand where the ground is painted as forest.
    /// </summary>
    public static class GroundShader
    {
        /// <summary>The haze between the eye and what it sees, thinner higher up, and its colour.</summary>
        public const string Air = @"
const float HAZE_HEIGHT = 1700.0; // m up for the haze to thin to a third
vec3 horizon_colour(vec3 dir, vec3 sun) {
    float s = max(dot(normalize(vec3(dir.x, 0.0, dir.z) + 1e-4), normalize(vec3(sun.x, 0.0, sun.z))), 0.0);
    return mix(vec3(0.50, 0.63, 0.80), vec3(0.78, 0.76, 0.72), 0.75 * s * s * s);
}
vec4 haze_between(vec3 eye, vec3 at, vec3 sun) {
    vec3 d = at - eye;
    float dist = length(d), up = d.y / HAZE_HEIGHT;
    float thick = exp(-max(eye.y, 0.0) / HAZE_HEIGHT) * (abs(up) > 1e-3 ? (1.0 - exp(-up)) / up : 1.0);
    float deep = dist * (2.7e-5 * thick + 2.5e-6) + pow(dist / 78000.0, 5.0) * 3.0;
    float a = 1.0 - exp(-deep);
    // Near haze scatters blue; a long way through it is as pale as the horizon.
    return vec4(mix(vec3(0.27, 0.42, 0.68), horizon_colour(d / dist, sun), smoothstep(0.0, 0.75, a)), a);
}
";

        /// <summary>Reading the map, and what grows where.</summary>
        private const string Map = @"
uniform sampler2D heights : filter_linear_mipmap, repeat_enable;
uniform sampler2D slopes : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform sampler2D land : hint_default_white, filter_linear_mipmap, repeat_enable;
uniform sampler2D detail : filter_linear_mipmap, repeat_enable;
uniform float tile;
uniform float cell;
uniform vec2 origin;
uniform vec3 sun_dir;
uniform float haze;
uniform sampler2D river : filter_linear, repeat_disable;
uniform sampler2D rapids : filter_linear, repeat_disable;
uniform float river_length;
uniform vec4 river_at;     // where the river's part of the map starts and its size, m
uniform sampler2D cloud_shade : filter_linear_mipmap, repeat_enable;
uniform float cloud_tile;
uniform float cloud_base;
uniform vec3 eye;
uniform vec4 field;        // the airfield: sim x, z, and the way its runway lies (0, 0: none)

// Godot z is sim -z; the height grid is in sim x, z.
vec2 map_uv(vec2 xz) { return (vec2(xz.x, -xz.y) + origin) / tile; }

float H(vec2 xz, float lod) { return textureLod(heights, map_uv(xz), lod).r; }

// The river near here: metres past its edge (less than 0 on it), metres along, level, metres off its middle.
vec4 river_near(vec2 xz) {
    const vec4 none = vec4(9999.0, 0.0, -1000.0, 0.0);
    if (river_at.z == 0.0) return none;
    vec2 uv = (mod(vec2(xz.x, -xz.y) + origin - 0.5 * cell - river_at.xy, vec2(tile)) + 0.5 * cell) / river_at.zw;
    if (max(uv.x, uv.y) > 1.0) return none;
    vec4 r = textureLod(river, uv, 0.0);
    return vec4(abs(r.x) - r.w, r.yz, r.x);
}

// How much sun gets past the mountains and the clouds.
float sun_at(vec3 at, float past_land) {
    vec2 over = at.xz + sun_dir.xz * max(cloud_base - at.y, 0.0) / sun_dir.y;
    return past_land * (1.0 - 0.72 * textureLod(cloud_shade, over / cloud_tile, 0.0).r * smoothstep(cloud_base + 300.0, cloud_base - 200.0, at.y));
}

// How much forest wants to stand here: none below 0.1, thick above 0.85 (thicket()). up: the ground's upright part (1 = flat).
float forest_at(vec2 xz, float h, float up, vec4 lay, float big, float mid, float fine) {
    float f = (fine - 0.5) * 0.75 + (big - 0.5) * 2.6 + (mid - 0.5) * 1.5 + lay.b * 1.0 + (0.5 - lay.a) * 0.9 + 0.12;
    f += smoothstep(250.0, 900.0, h) * 0.45;                                   // the foothills are wooded
    f -= smoothstep(1450.0, 2050.0, h + (mid - 0.5) * 500.0) * 5.0;            // the tree line
    f -= smoothstep(0.80, 0.66, up) * 1.8;                                     // too steep
    f -= smoothstep(22.0, 6.0, h) * 1.5;                                       // the beach
    if (field.zw != vec2(0.0)) f -= smoothstep(1300.0, 900.0, length(vec2(xz.x, -xz.y) - field.xy)) * 3.0;
    return f;
}
float thicket(float f) { return smoothstep(0.10, 0.85, f); }
";

        /// <summary>The airfield's runway, taxiway and apron.</summary>
        private const string Paving = @"
uniform vec2 runway;       // half its length and width
uniform float burnt;
// How much of a pixel (blur m wide) a rectangle covers.
float slab(vec2 p, vec2 at, vec2 size, float blur) {
    vec2 d = abs(p - at) - size, w = min(vec2(1.0), 2.0 * size / blur);
    vec2 c = 1.0 - smoothstep(vec2(-0.5 * blur), vec2(0.5 * blur), d);
    return c.x * c.y * w.x * w.y;
}

// The airfield's paving over the ground's colour. p: across it to the right, and along it (m from its middle).
vec3 paved(vec3 col, vec2 p, float blur, float fine, float grain, float snow) {
    const float RUN = -150.0, TAXI = -100.0;
    float L = runway.x, W = runway.y;
    vec3 asphalt = vec3(0.085, 0.09, 0.1) * (0.85 + 0.3 * grain), concrete = vec3(0.40, 0.395, 0.37) * (0.88 + 0.24 * fine);
    vec3 white = vec3(0.85), yellow = vec3(0.8, 0.6, 0.08);
    // Mown grass round it all, or snow rolled flat.
    vec3 lawn = mix(vec3(0.27, 0.34, 0.13), vec3(0.62, 0.65, 0.70), snow);
    col = mix(col, lawn * (0.94 + 0.12 * step(0.5, fract(p.y / 60.0))), 0.7 * slab(p, vec2(RUN + 45.0, 0.0), vec2(125.0, L + 60.0), 40.0));
    // Taxiway, its links to the runway, and the apron the hangars stand on.
    float taxi = slab(p, vec2(TAXI, 0.0), vec2(9.0, L - 8.0), blur);
    vec2 q = vec2(p.x, abs(p.y)); // links at both ends and either side of the middle
    taxi = max(taxi, max(slab(q, vec2(0.5 * (RUN + TAXI), L - 17.0), vec2(30.0, 9.0), blur), slab(q, vec2(0.5 * (RUN + TAXI), 200.0), vec2(30.0, 9.0), blur)));
    float apron = slab(p, vec2(-14.0, 0.0), vec2(82.0, 92.0), blur);
    col = mix(col, asphalt * 1.7, taxi);
    col = mix(col, concrete, apron);
    vec2 joint = abs(fract(p / 10.0) - 0.5) * 10.0;
    col *= 1.0 - 0.25 * apron * (1.0 - smoothstep(0.1, 0.1 + 0.5 * blur, 5.0 - max(joint.x, joint.y))) * clamp(1.0 - blur / 3.0, 0.0, 1.0);
    float lead = max(slab(p, vec2(TAXI, 0.0), vec2(0.3, L - 17.0), blur), max(slab(p, vec2(-50.0, 0.0), vec2(0.3, 70.0), blur), slab(vec2(p.x, abs(p.y)), vec2(-75.0, 70.0), vec2(25.0, 0.3), blur)));
    for (int i = -1; i <= 1; i++) lead = max(lead, slab(p, vec2(-19.0, 34.0 * float(i)), vec2(31.0, 0.3), blur));
    col = mix(col, yellow, lead);
    // The runway: edge lines, centre dashes, threshold bars, aiming points, and the rubber where they touch down.
    float strip = slab(p, vec2(RUN, 0.0), vec2(W, L), blur);
    float x = p.x - RUN, a = abs(x), end = L - abs(p.y);
    vec3 run = asphalt * (1.0 - 0.35 * slab(vec2(x, end), vec2(0.0, 260.0), vec2(8.0, 190.0), 30.0));
    float marks = slab(vec2(a, p.y), vec2(W - 1.5, 0.0), vec2(0.6, L - 3.0), blur);
    marks = max(marks, slab(vec2(x, abs(fract(p.y / 50.0) - 0.5) * 50.0), vec2(0.0), vec2(0.5, 15.0), blur) * step(60.0, end));
    for (int i = 0; i < 5; i++) marks = max(marks, slab(vec2(a, end), vec2(3.0 + 3.6 * float(i), 22.0), vec2(1.1, 16.0), blur));
    marks = max(marks, slab(vec2(a, end), vec2(9.0, 300.0), vec2(3.5, 24.0), blur));
    marks = max(marks, slab(vec2(a, end), vec2(9.0, 150.0), vec2(2.5, 11.0), blur));
    col = mix(col, mix(run, white, marks * (0.8 + 0.2 * grain)), strip);
    // Scorched ground round the buildings.
    float scorch = burnt * (1.0 - smoothstep(20.0, 105.0, length(p) + (fine - 0.5) * 90.0 + (grain - 0.5) * 30.0));
    return mix(col, vec3(0.035, 0.03, 0.028), 0.9 * scorch);
}
";

        /// <summary>The start of the ground's vertex shader: where this corner of the rings is (w), the land's height there (h) and the river's (water).</summary>
        private const string RingPlace = @"
void vertex() {
    // Rings of squares round the camera, each twice as coarse as the one inside it, on corners that never move over the land.
    // Near a ring's edge its odd corners slide onto the next ring's, so the two meet.
    float s = UV.x;
    vec2 w = VERTEX.xz + floor(eye.xz / (2.0 * s)) * 2.0 * s;
    vec2 off = abs(w - eye.xz) / (ring * s);
    float edge = smoothstep(0.66, 0.88, max(off.x, off.y));
    w -= mod(floor(w / s + 0.5), 2.0) * s * edge;
    float lod = max(log2(s / cell) - 1.0 + edge, 0.0);
    float h = H(w, lod);
    vec4 r = river_near(w);
    float water = r.x < 120.0 ? r.z : 0.0;
";

        public const string Ground = @"
shader_type spatial;
render_mode cull_back, world_vertex_coords;
" + Air + Map + @"
uniform sampler2D rock_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D forest_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D open_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D scree_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D foam_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D waves : filter_linear_mipmap, repeat_enable;
uniform float ring;        // cells from the middle of a ring of the grid to its edge
varying vec3 wpos;
varying float lit;         // sun getting past the mountains and the clouds
varying float soft;        // how much light leaks round a surface: leaves and snow
varying float gloss;       // the water's glitter: its roughness, 0 for land

// The same without the 50 m grid's corners, for shores.
float H_smooth(vec2 xz) {
    vec2 p = map_uv(xz) * tile / cell - 0.5, i = floor(p), f = p - i;
    vec2 w0 = (1.0 - f) * (1.0 - f) * (1.0 - f) / 6.0, w1 = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0;
    vec2 w3 = f * f * f / 6.0, w2 = 1.0 - w0 - w1 - w3, a = w0 + w1, b = w2 + w3;
    vec2 lo = (i - 0.5 + w1 / a) * cell / tile, hi = (i + 1.5 + w3 / b) * cell / tile;
    return a.y * (a.x * textureLod(heights, lo, 0.0).r + b.x * textureLod(heights, vec2(hi.x, lo.y), 0.0).r)
         + b.y * (a.x * textureLod(heights, vec2(lo.x, hi.y), 0.0).r + b.x * textureLod(heights, hi, 0.0).r);
}

// A texture that never shows its repeats: two of eight shifted copies, by a slow noise.
vec4 spread(sampler2D t, vec2 uv, float pick) {
    vec2 dx = dFdx(uv), dy = dFdy(uv);
    float k = pick * 8.0, i = floor(k), f = k - i;
    vec4 a = textureGrad(t, uv + sin(vec2(3.0, 7.0) * i) * 7.3, dx, dy);
    vec4 b = textureGrad(t, uv + sin(vec2(3.0, 7.0) * (i + 1.0)) * 7.3, dx, dy);
    return mix(a, b, smoothstep(0.38, 0.62, f - 0.3 * (a.b - b.b)));
}

" + Paving + @"
" + RingPlace + @"    VERTEX = vec3(w.x, max(h, water), w.y);
    NORMAL = vec3(0.0, 1.0, 0.0);
    wpos = VERTEX;
}

void fragment() {
    vec2 xz = wpos.xz, uv = map_uv(xz);
    float dist = length(wpos - eye);
    float pixel = max(length(fwidth(xz)), 1e-3);
    vec2 sl = texture(slopes, uv).rg;
    vec4 lay = texture(land, uv);
    vec3 n = normalize(vec3(-sl.x, 1.0, sl.y));
    float h = wpos.y, up = n.y;

    float big = texture(detail, xz / 23000.0).r;
    float mid = texture(detail, xz / 3100.0).r;
    float fine = texture(detail, xz / 420.0).r;
    float grain = texture(detail, xz / 61.0).r;
    float pick = texture(detail, xz / 1900.0 + 0.37).r;

    lit = sun_at(wpos, lay.r);
    float ao = lay.g;
    soft = 0.0;
    gloss = 0.0;

    // ---- water: the sea and lakes at 0, the river at its own level
    vec4 r = river_near(xz);
    bool stream = r.x < 180.0;
    float rapid = stream ? textureLod(rapids, vec2(r.y / river_length, 0.5), 0.0).r : 0.0;
    float level = stream ? max(r.z, 0.0) : 0.0;
    float depth = -1.0;
    if (h < level + 12.0) depth = level - H_smooth(xz) + (fine - 0.5) * 2.6 + (grain - 0.5) * 1.2;
    float wet = smoothstep(-0.5 * min(pixel, 60.0) * 0.05 - 0.05, 0.05, depth);

    vec3 col = vec3(0.0);
    vec3 bump = vec3(0.0);
    float rough = 0.95, foam = 0.0;

    if (wet < 1.0) {
        // ---- what lies here
        float steep = 1.0 - up;
        float ridge = lay.a - 0.5;
        float jag = (fine - 0.5) * 0.10 + (grain - 0.5) * 0.05 + (mid - 0.5) * 0.10;
        float rocky = smoothstep(0.20, 0.30, steep + jag + ridge * 0.10 + smoothstep(1500.0, 3200.0, h) * 0.05);
        float north = n.z * -1.0; // the shaded side keeps its snow lower down
        float snow = smoothstep(1950.0, 2500.0, h + north * 500.0 + (mid - 0.5) * 700.0 + (fine - 0.5) * 350.0 - ridge * 500.0);
        float cold = smoothstep(2300.0, 3500.0, h + north * 400.0);
        float cling = 1.0 - smoothstep(0.24 + 0.10 * cold, 0.38 + 0.14 * cold, steep + jag * 1.3 + ridge * 0.12);
        snow *= cling;
        float want = forest_at(xz, h, up, lay, big, mid, fine);
        // The edge breaks up into clumps and lone trees, not a line.
        float wood = thicket(want + (grain - 0.5) * 1.1 + (texture(detail, xz / 170.0 + 0.5).r - 0.5) * 0.9);
        float high = smoothstep(1250.0, 1950.0, h + (mid - 0.5) * 600.0);
        float loose = smoothstep(0.10, 0.19, steep + jag) * smoothstep(0.15, 0.6, high + 0.5 * smoothstep(0.62, 0.4, lay.a));
        // The foot of a gorge is boulders fallen from its walls.
        float fallen = smoothstep(0.66, 0.50, lay.g + (fine - 0.5) * 0.12) * (stream ? 1.0 : 0.6);
        loose = max(loose, fallen);
        wood *= 1.0 - 0.9 * fallen;

        // ---- open ground: meadow, dry grass on the crests, tundra higher up
        vec4 o = spread(open_map, xz / 170.0, pick);
        vec4 o2 = texture(open_map, xz / 1130.0 + 0.4);
        float tone = (o.a - 0.5) * 0.9 + (o2.a - 0.5) * 0.9;
        float lush = clamp(0.42 + lay.b * 1.1 - ridge * 1.6 + (mid - 0.5) * 2.2 + (big - 0.5) * 1.4 + tone * 0.35, 0.0, 1.0);
        vec3 meadow = mix(vec3(0.200, 0.184, 0.098), vec3(0.082, 0.128, 0.038), lush);
        // Scrub and young trees thicken towards the wood.
        meadow = mix(meadow, vec3(0.062, 0.082, 0.032), 0.75 * smoothstep(-0.55, 0.45, want + (o.a - 0.5) * 0.8 + (grain - 0.5) * 0.6));
        meadow = mix(meadow, vec3(0.150, 0.145, 0.085), high);
        float weave = (texture(detail, xz / 148.0 + 0.2).r - 0.5) * exp(-pixel / 3.0);
        meadow = mix(meadow, vec3(0.055, 0.085, 0.028), smoothstep(0.52, 0.70, fine * 0.55 + o2.a * 0.45) * 0.55 * lush); // rough patches
        col = meadow * (1.0 + 0.75 * tone + 0.9 * weave);
        float near = exp(-pixel / 1.6);
        bump = vec3(o.r - 0.5, 0.0, o.g - 0.5) * 1.6 * near;
        col *= 0.70 + 0.6 * mix(0.5, o.b, 0.8);

        // ---- scree and gravel
        float sand = smoothstep(9.0, 2.5, h - level + (fine - 0.5) * 7.0) * (1.0 - smoothstep(0.05, 0.2, steep));
        if (stream) sand *= smoothstep(70.0, 12.0, r.x + (fine - 0.5) * 70.0 + (grain - 0.5) * 25.0);
        if (max(loose, sand) > 0.01) {
            vec4 s = spread(scree_map, xz / 95.0, pick);
            vec3 stones = mix(vec3(0.17, 0.155, 0.135), vec3(0.30, 0.28, 0.25), s.a) * (0.55 + 0.7 * s.b);
            float k = smoothstep(0.35, 0.65, loose + (s.b - 0.5) * 0.5);
            col = mix(col, stones, k);
            bump = mix(bump, vec3(s.r - 0.5, 0.0, s.g - 0.5) * 2.0, k);
            vec3 beach = mix(vec3(0.30, 0.26, 0.19), vec3(0.23, 0.21, 0.18), s.a) * (0.8 + 0.4 * s.b);
            beach *= mix(0.55, 1.0, smoothstep(0.0, 1.6, h - level + (grain - 0.5))); // wet at the edge
            col = mix(col, beach, sand);
            bump *= 1.0 - 0.6 * sand;
            wood *= 1.0 - sand;
        }

        // ---- forest: tree tops from above
        if (wood > 0.01) {
            vec4 t = spread(forest_map, xz / 210.0, pick);
            float close = exp(-pixel / 3.0);
            float k = smoothstep(0.22, 0.72, wood + (t.b - 0.62) * 0.55 * close + (grain - 0.5) * 0.5);
            float kind = clamp((t.a - 0.5) * 0.8 + (mid - 0.5) * 2.0 + 0.4 - high * 0.4, 0.0, 1.0);
            vec3 leaves = mix(vec3(0.022, 0.038, 0.019), vec3(0.055, 0.074, 0.027), kind);
            leaves *= mix(0.95, 0.25 + 1.25 * t.b, close);
            col = mix(col, leaves, k);
            bump = mix(bump, vec3(t.r - 0.5, 0.0, t.g - 0.5) * 2.0 * close, k);
            ao *= mix(1.0, 0.55 + 0.5 * t.b, k * close);
            soft = 0.25 * k;
        }

        // ---- bare rock, its beds level and its cracks upright
        if (rocky > 0.01) {
            // Laid on the drawn surface, not the smoothed slope, or it smears at the foot of a wall.
            vec3 side = abs(normalize(cross(dFdx(wpos), dFdy(wpos)))) + 0.02 * (fine - 0.5);
            float flat_ = smoothstep(0.48, 0.70, side.y);
            float ew = side.x - side.z + (fine - 0.5) * 0.35 + (grain - 0.5) * 0.35;
            float bend = (mid - 0.5) * 160.0;
            vec4 k = vec4(0.0); vec3 kb = vec3(0.0); float big_tone = 0.0;
            if (flat_ < 0.99) {
                vec2 q = mix(vec2(xz.x, -h - bend), vec2(xz.y, -h - bend), step(0.0, ew));
                vec3 along = ew > 0.0 ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0);
                vec4 a = spread(rock_map, q / 230.0, pick);
                vec4 b = texture(rock_map, q / 1370.0 + 0.2);
                float far_ = smoothstep(2000.0, 9000.0, dist);
                vec4 m = spread(rock_map, q / 590.0 + 0.6, pick);
                k = a;
                kb = (along * (a.r - 0.5) + vec3(0.0, -1.0, 0.0) * (a.g - 0.5)) * mix(1.5, 0.4, far_) + (along * (m.r - 0.5) + vec3(0.0, -1.0, 0.0) * (m.g - 0.5)) * 1.1
                   + (along * (b.r - 0.5) + vec3(0.0, -1.0, 0.0) * (b.g - 0.5)) * 1.1;
                k.ba = mix(k.ba, m.ba, 0.45 + 0.45 * far_);
                if (dist < 1500.0) { // stones and cracks, close by
                    vec4 c = texture(rock_map, q / 43.0);
                    float w = 1.0 - smoothstep(500.0, 1500.0, dist);
                    kb += (along * (c.r - 0.5) + vec3(0.0, -1.0, 0.0) * (c.g - 0.5)) * 1.3 * w;
                    k.b = mix(k.b, k.b * (0.45 + 1.1 * c.b), 0.6 * w);
                }
                big_tone = b.a * 0.35 + m.a * 0.35 + b.b * 0.3;
            }
            if (flat_ > 0.01) {
                vec4 a = spread(rock_map, xz / 260.0, pick);
                k = mix(k, a, flat_);
                kb = mix(kb, vec3(a.r - 0.5, 0.0, a.g - 0.5) * 1.6, flat_);
                big_tone = mix(big_tone, o2.b, flat_);
            }
            vec3 stone = mix(vec3(0.070, 0.066, 0.064), vec3(0.290, 0.262, 0.225), clamp(k.a * 0.70 + big_tone * 0.60 - 0.15, 0.0, 1.0));
            stone = mix(stone, stone * vec3(1.18, 0.98, 0.80), smoothstep(0.45, 0.7, big) * 0.7); // warmer in some places
            float bed = texture(detail, vec2(big * 0.9, (h + bend * 2.2 + dot(xz, vec2(0.05, 0.08))) / 1500.0)).r + (fine - 0.5) * 0.16; // beds that run the length of the range
            stone *= mix(0.82, 1.14, smoothstep(0.40, 0.60, bed));
            stone *= 0.40 + 0.95 * k.b;
            // Moss and grass hold on to the ledges low down.
            float ledge = smoothstep(0.55, 0.8, k.b + (0.42 - steep) * 0.7 + (fine - 0.5) * 0.3) * (1.0 - high);
            stone = mix(stone, vec3(0.080, 0.092, 0.042), 0.55 * ledge * smoothstep(0.5, 0.3, steep));
            float w = smoothstep(0.30, 0.70, rocky + (k.b - 0.5) * 0.45);
            col = mix(col, stone, w);
            bump = mix(bump, kb, w);
            ao *= mix(1.0, 0.22 + 1.0 * smoothstep(0.1, 0.9, k.b), w);
            soft *= 1.0 - w;
            snow *= mix(1.0, smoothstep(0.30, 0.60, k.b * 0.6 + snow * 0.55), w);
        }

        if (snow > 0.01) {
            float w = smoothstep(0.25, 0.6, snow + (o.b - 0.5) * 0.25);
            col = mix(col, vec3(0.74, 0.78, 0.84) * (0.96 + 0.08 * tone), w);
            bump *= 1.0 - 0.8 * w;
            soft = mix(soft, 0.18, w);
            ao = mix(ao, 1.0, 0.3 * w);
            rough = mix(rough, 0.6, w);
        }
        // Tones a kilometre wide, so no hillside is one flat colour.
        col *= (0.86 + 0.28 * mid) * mix(1.15, 1.0, snow);

        if (field.zw != vec2(0.0)) {
            vec2 s = vec2(xz.x, -xz.y) - field.xy, p = vec2(dot(s, vec2(field.w, -field.z)), dot(s, field.zw));
            if (max(abs(p.x), abs(p.y)) < 900.0) {
                col = paved(col, p, max(pixel * 0.7, 0.02), fine, grain, smoothstep(2050.0, 2300.0, h));
                bump *= max(smoothstep(400.0, 900.0, max(abs(p.x), abs(p.y))), 0.15);
            }
        }
    }

    vec3 face = normalize(n + bump - n * dot(bump, n));

    if (wet > 0.0) {
        float still = 1.0 - (stream ? smoothstep(0.05, 0.5, rapid) : 0.0);
        float rip = mix(1.0, 0.25, smoothstep(1500.0, 16000.0, dist));
        vec2 a = texture(waves, xz / 310.0 + TIME * vec2(0.008, 0.005)).rg - 0.5;
        vec2 b = texture(waves, xz / 77.0 - TIME * vec2(0.013, 0.021)).rg - 0.5;
        vec2 c = texture(waves, xz / 1900.0 + TIME * vec2(0.001, 0.002)).rg - 0.5;
        float gust = smoothstep(0.35, 0.65, texture(detail, xz / 5200.0 + TIME * 0.0006).r);
        vec2 slope = (a * 0.20 + b * 0.20 * exp(-pixel / 3.0) + c * 0.07) * rip * mix(0.45, 1.0, gust);
        float white = 0.0, froth = 1.0;
        if (stream) {
            // White water: streaks torn along the current where it runs steeply, thicker behind the rocks in its bed.
            float speed = mix(3.0, 11.0, rapid);
            vec2 at = vec2(r.w, r.y);
            float bed = texture(detail, at / vec2(240.0, 640.0) + 0.6).r; // stays put: rocks and drops
            float run = clamp(rapid * 1.6 + (bed - 0.5) * 2.4, 0.0, 1.15) * smoothstep(0.03, 0.25, rapid);
            // Two sheets at different speeds, so the pattern boils instead of sliding by.
            vec2 f1 = texture(foam_map, (at - vec2(0.0, TIME * speed)) / vec2(170.0, 260.0)).rg;
            vec2 f2 = texture(foam_map, (at - vec2(0.0, TIME * speed * 0.7)) / vec2(-61.0, 97.0) + 0.4).rg;
            float s2 = f1.r, s3 = f2.r;
            float torn = f1.r * 0.55 + f2.r * 0.45, lace = max(f1.g * 0.8, f2.g);
            float thick = smoothstep(0.66 - 0.26 * run, 0.86 - 0.18 * run, torn);
            float strings = smoothstep(0.50, 0.95, lace) * smoothstep(0.52 - 0.32 * run, 0.70 - 0.20 * run, torn);
            white = min(run * 1.2, 1.0) * max(thick * (0.62 + 0.38 * f2.g + 0.3 * (f2.r - 0.5)), 0.6 * strings);
            froth = clamp(0.55 + (torn - 0.45) * 1.6 + (f2.g - 0.4) * 0.35, 0.35, 1.0); // hollows in it are greyer
            slope += (vec2(s2, s3) - 0.5) * 0.6 * rapid;
        }
        // Where it laps the shore.
        float lap = smoothstep(1.6, 0.0, depth + 0.5 * sin(TIME * 0.7 + fine * 40.0)) * smoothstep(0.35, 0.6, grain) * exp(-pixel / 5.0);
        white = max(white, 0.55 * lap);
        vec3 shallow = stream ? vec3(0.050, 0.105, 0.090) : vec3(0.060, 0.150, 0.140);
        vec3 deep = stream ? vec3(0.016, 0.048, 0.050) : vec3(0.008, 0.034, 0.052);
        vec3 body = mix(shallow, deep, 1.0 - exp(-max(depth, 0.0) / (stream ? 2.2 : 7.0)));
        body = mix(vec3(0.17, 0.15, 0.11), body, 1.0 - exp(-max(depth, 0.0) / 0.9));
        body = mix(body, mix(vec3(0.26, 0.35, 0.37), vec3(0.64, 0.69, 0.70), froth) * mix(vec3(1.22, 1.0, 0.80), vec3(1.0), lit), white); // the sky alone turns it too blue in the shade
        foam = white * wet;
        vec3 wn = normalize(vec3(-slope.x, 1.0, -slope.y));

        // The far shore and the mountains in it: walk along the mirrored view until it runs into the land.
        vec3 v = normalize(wpos - eye), m = reflect(v, normalize(vec3(-slope.x * 0.35, 1.0, -slope.y * 0.35)));
        m.y = max(m.y, 0.02);
        if (white < 0.9 && m.y < 0.75) {
            float step_ = 40.0, t = 40.0, over = 0.0, before = 0.0;
            for (int i = 0; i < 20; i++) {
                vec3 q = wpos + m * t;
                float gap = q.y - H(q.xz, 0.0);
                if (gap < 0.0) {
                    q = wpos + m * mix(before, t, over / (over - gap)); // where between the last two steps it went in
                    vec2 quv = map_uv(q.xz), qs = textureLod(slopes, quv, 1.0).rg;
                    vec4 ql = textureLod(land, quv, 1.0);
                    vec3 qn = normalize(vec3(-qs.x, 1.0, qs.y));
                    vec3 qc = mix(vec3(0.07, 0.09, 0.04), vec3(0.17, 0.155, 0.135), smoothstep(0.18, 0.32, 1.0 - qn.y));
                    qc *= 0.6 + 0.8 * textureLod(rock_map, vec2(q.x + q.z, q.y) / 590.0, 3.0).b;
                    qc = mix(qc, vec3(0.7, 0.74, 0.8), smoothstep(2300.0, 2800.0, q.y) * step(0.75, qn.y));
                    qc *= max(dot(qn, sun_dir), 0.0) * ql.r * 1.7 + vec3(0.32, 0.40, 0.52) * ql.g;
                    vec4 qa = haze_between(eye, q, sun_dir);
                    RADIANCE = vec4(mix(qc, qa.rgb, qa.a * haze), 0.92);
                    break;
                }
                over = gap;
                before = t;
                t += step_;
                step_ *= 1.25;
            }
        }
        col = mix(col, body, wet);
        face = normalize(mix(face, wn, wet));
        rough = mix(rough, mix(mix(0.08, 0.22, smoothstep(1000.0, 20000.0, dist)), 0.8, white), wet);
        gloss = wet * (1.0 - white) * mix(0.10, 0.26, smoothstep(500.0, 15000.0, dist));
        ao = mix(ao, 1.0, wet);
        soft *= 1.0 - wet;
        SPECULAR = mix(0.12, 0.5, wet * (1.0 - white));
    } else SPECULAR = 0.12;

    ALBEDO = col;
    ROUGHNESS = rough;
    // Light off the sky and the sunlit land around, which reaches into the shadows.
    // It comes mostly from above and from the sunny side opposite, so ledges and cracks show in the shade too.
    float form = clamp(0.62 + dot(face - n, vec3(0.45, 0.85, 0.55)) * 1.1, 0.12, 1.9) / 0.62;
    EMISSION = col * (1.0 - (wet - foam) * 0.8) * ao * mix(form, 1.0, wet) * (vec3(0.30, 0.36, 0.44) * (0.6 + 0.4 * face.y) + vec3(0.13, 0.11, 0.08) * (1.0 - 0.5 * face.y));
    AO = ao;
    AO_LIGHT_AFFECT = 0.0;
    NORMAL = normalize((VIEW_MATRIX * vec4(face, 0.0)).xyz);
    vec4 air = haze_between(eye, wpos, sun_dir);
    FOG = vec4(air.rgb, air.a * haze);
}

void light() {
    float d = dot(NORMAL, LIGHT);
    float to = clamp((d + soft) / (1.0 + soft), 0.0, 1.0) * ATTENUATION * (LIGHT_IS_DIRECTIONAL ? lit : 1.0);
    DIFFUSE_LIGHT += to * LIGHT_COLOR / PI;
    if (gloss > 0.0) {
        vec3 hv = normalize(LIGHT + VIEW);
        float nh = clamp(dot(NORMAL, hv), 0.0, 1.0), a = gloss * gloss, k = max(nh * nh * (a * a - 1.0) + 1.0, 1e-4);
        float fr = 0.02 + 0.98 * pow(1.0 - clamp(dot(VIEW, hv), 0.0, 1.0), 5.0);
        SPECULAR_LIGHT += min(a * a / (PI * k * k), 60.0) * fr * 0.25 * to * LIGHT_COLOR / PI;
    }
}
";

        /// <summary>The simple look has no tone curve to lift its colours to the normal look's, so they are lifted here.</summary>
        public const string Gain = "\nconst float GAIN = 1.25;\n";

        /// <summary>
        /// The same land for <see cref="Graphics.Simple"/>: the map's own slopes, shadows and forests in plain colours, lit here
        /// rather than by the engine, with the haze worked out at the corners instead of every pixel.
        /// </summary>
        public const string SimpleGround = @"
shader_type spatial;
render_mode unshaded, cull_back, world_vertex_coords, shadows_disabled, fog_disabled;
" + Gain + Air + Map + @"
uniform float ring;
" + Paving + @"
varying vec3 wpos;
varying vec4 air;
varying float big;
" + RingPlace + @"
    VERTEX = vec3(w.x, max(h, water), w.y);
    wpos = VERTEX;
    big = textureLod(detail, w / 23000.0, 0.0).r;
    air = haze_between(eye, wpos, sun_dir);
}

void fragment() {
    vec2 xz = wpos.xz, uv = map_uv(xz);
    vec2 sl = texture(slopes, uv).rg;
    vec4 lay = texture(land, uv);
    vec3 n = normalize(vec3(-sl.x, 1.0, sl.y));
    float mid = texture(detail, xz / 3100.0).r, fine = texture(detail, xz / 420.0).r, grain = texture(detail, xz / 61.0).r;
    float h = wpos.y, steep = 1.0 - n.y, ridge = lay.a - 0.5;
    vec4 r = river_near(xz);
    float level = r.x < 180.0 ? max(r.z, 0.0) : 0.0;
    float depth = h < level + 12.0 ? level - H(xz, 0.0) + (fine - 0.5) * 2.0 : -1.0;
    vec3 col;
    if (depth > 0.0) {
        vec3 v = normalize(wpos - eye);
        float fresnel = 0.02 + 0.75 * pow(1.0 - clamp(-v.y, 0.0, 1.0), 5.0);
        col = mix(vec3(0.060, 0.170, 0.190), vec3(0.018, 0.085, 0.160), smoothstep(0.0, 14.0, depth)) * (0.85 + 0.3 * grain);
        col = mix(col, vec3(0.36, 0.50, 0.70), fresnel) * (0.55 + 0.45 * lay.r);
    } else {
        float high = smoothstep(1250.0, 1950.0, h + (mid - 0.5) * 600.0), jag = (fine - 0.5) * 0.10 + (grain - 0.5) * 0.05;
        col = mix(vec3(0.200, 0.184, 0.098), vec3(0.082, 0.128, 0.038), clamp(0.42 + lay.b * 1.1 - ridge * 1.6 + (mid - 0.5) * 2.2, 0.0, 1.0));
        col = mix(col, vec3(0.150, 0.145, 0.085), high);
        float wood = thicket(forest_at(xz, h, n.y, lay, big, mid, fine) + (grain - 0.5) * 1.1);
        col = mix(col, vec3(0.070, 0.098, 0.038), smoothstep(0.3, 0.6, wood));
        float rocky = smoothstep(0.20, 0.30, steep + jag + ridge * 0.10);
        col = mix(col, vec3(0.165, 0.150, 0.132), rocky);
        float sand = smoothstep(7.0, 2.0, h - level + (fine - 0.5) * 7.0) * (1.0 - smoothstep(0.05, 0.2, steep));
        if (level > 0.0) sand *= smoothstep(70.0, 12.0, r.x);
        col = mix(col, vec3(0.25, 0.22, 0.17), sand);
        float snow = smoothstep(1950.0, 2500.0, h - n.z * 500.0 + (mid - 0.5) * 700.0 + (fine - 0.5) * 350.0 - ridge * 500.0);
        col = mix(col, vec3(0.74, 0.78, 0.84), snow * (1.0 - smoothstep(0.28, 0.44, steep + jag)));
        col *= 0.55 + 0.45 * fine + 0.45 * grain; // what rushes past, low down
        if (field.zw != vec2(0.0)) {
            vec2 s = vec2(xz.x, -xz.y) - field.xy, p = vec2(dot(s, vec2(field.w, -field.z)), dot(s, field.zw));
            if (max(abs(p.x), abs(p.y)) < 900.0) col = paved(col, p, max(length(fwidth(xz)) * 0.7, 0.02), fine, grain, 0.0);
        }
        col *= vec3(2.5, 2.35, 2.1) * max(dot(n, sun_dir), 0.0) * lay.r + vec3(0.90, 1.02, 1.15) * lay.g;
    }
    ALBEDO = mix(col, air.rgb, air.a * haze) * GAIN;
}
";


        /// <summary>
        /// Trees that stand up, near the camera only: one instance for each square of a grid that moves with it by whole squares.
        /// Each finds its own ground, and folds away to nothing where no forest is painted. Farther out the painted one is enough.
        /// </summary>
        public const string Trees = @"
shader_type spatial;
render_mode cull_back, world_vertex_coords, specular_disabled;
" + Air + Map + @"
uniform float spacing;     // m between trees
uniform float from;        // m from the camera they start and stop
uniform float to;
varying vec3 wpos;
varying float lit;
varying float sky;
varying vec3 leaf;

vec4 hash(vec2 p) {
    vec4 q = fract(vec4(p.xyxy) * vec4(0.1031, 0.1030, 0.0973, 0.1099));
    q += dot(q, q.wzxy + 33.33);
    return fract((q.xxyz + q.yzzw) * q.zywx);
}

void vertex() {
    vec2 id = floor(eye.xz / spacing) + floor(MODEL_MATRIX[3].xz + 0.5);
    vec4 k = hash(id);
    vec2 xz = (id + 0.15 + 0.7 * k.xy) * spacing;
    vec3 part = VERTEX - MODEL_MATRIX[3].xyz; // the tree itself, 1 m high
    float d = length(xz - eye.xz);
    float size = smoothstep(to, to * 0.72, d) * step(from, d);
    vec2 uv = map_uv(xz);
    if (size > 0.0) {
        vec2 sl = textureLod(slopes, uv, 0.0).rg;
        vec4 lay = textureLod(land, uv, 0.0);
        float h = H(xz, 0.0), up = 1.0 / sqrt(1.0 + dot(sl, sl));
        float big = textureLod(detail, xz / 23000.0, 0.0).r, mid = textureLod(detail, xz / 3100.0, 0.0).r;
        float wood = thicket(forest_at(xz, h, up, lay, big, mid, textureLod(detail, xz / 420.0, 0.0).r)
            + (textureLod(detail, xz / 61.0, 0.0).r - 0.5) * 1.1 + (textureLod(detail, xz / 170.0 + 0.5, 0.0).r - 0.5) * 0.9);
        vec4 r = river_near(xz);
        if (r.x < 180.0) wood *= smoothstep(8.0, 45.0, r.x) * step(r.z + 2.0, h);
        // A few stand alone out on the grass near the wood.
        size *= smoothstep(k.z - 0.02, k.z + 0.12, wood * 1.15 - 0.10 + 0.05 * step(0.0, wood - 0.01));
        size *= mix(0.55, 1.4, k.w * k.w) * step(0.10, fract(k.z * 7.0 + k.x)) * mix(1.0, 0.6, smoothstep(1100.0, 1800.0, h));
        float tall = 13.0, wide = 7.6 + 1.6 * (spacing / 9.0 - 1.0);
        wpos = vec3(xz.x, h - 0.6, xz.y) + part * vec3(wide, tall, wide) * size;
        lit = sun_at(wpos, lay.r);
        sky = lay.g * mix(0.35, 1.0, part.y);
        float kind = clamp((k.w - 0.5) * 0.9 + (mid - 0.5) * 2.0 + 0.4, 0.0, 1.0);
        leaf = mix(vec3(0.026, 0.044, 0.023), vec3(0.066, 0.086, 0.032), kind) * (0.8 + 0.5 * k.x) * mix(0.45, 1.25, part.y);
    }
    VERTEX = size > 0.01 ? wpos : vec3(eye.x, -900.0, eye.z);
}

void fragment() {
    // Boughs: light tips over dark gaps, too fine to see from afar.
    float near = 1.0 - smoothstep(250.0, 900.0, length(wpos - eye));
    float bough = texture(detail, vec2(wpos.x + wpos.z, wpos.y * 1.6) / 21.0).r * 0.6 + texture(detail, vec2(wpos.x - wpos.z, wpos.y * 2.2) / 8.0).r * 0.4;
    vec3 col = leaf * mix(1.0, smoothstep(0.30, 0.68, bough) * 1.7 + 0.15, near);
    ALBEDO = col;
    ROUGHNESS = 1.0;
    EMISSION = col * sky * vec3(0.40, 0.44, 0.48);
    vec4 air = haze_between(eye, wpos, sun_dir);
    FOG = vec4(air.rgb, air.a * haze);
}

void light() {
    DIFFUSE_LIGHT += clamp((dot(NORMAL, LIGHT) + 0.35) / 1.35, 0.0, 1.0) * ATTENUATION * (LIGHT_IS_DIRECTIONAL ? lit : 1.0) * LIGHT_COLOR / PI;
}
";

        public const string Sky = @"
shader_type sky;
" + Air + @"
uniform vec3 sun_dir;
uniform float glare = 900.0; // higher: a smaller glare round the sun
uniform float gain = 1.0;
void sky() {
    float up = max(EYEDIR.y, 0.0), s = max(dot(EYEDIR, sun_dir), 0.0);
    vec3 col = mix(horizon_colour(EYEDIR, sun_dir), vec3(0.17, 0.35, 0.68), 1.0 - exp(-up * 7.0));
    col = mix(col, vec3(0.045, 0.125, 0.36), 1.0 - exp(-up * 1.5));
    col += vec3(1.0, 0.85, 0.62) * (pow(s, glare) * 1.5 + pow(s, 60.0) * 0.16 + pow(s, 8.0) * 0.07);
    col = mix(col, vec3(14.0, 12.6, 10.5), smoothstep(0.99992, 0.99997, s));
    COLOR = col * gain;
}
";
    }
}
