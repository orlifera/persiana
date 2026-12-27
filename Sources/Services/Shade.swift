/// Light through a window onto a wall. The result is see-through: shade darkens the wallpaper, light warms it a little.
let shadeShader = """
struct U { float2 size; float time, strength, softness, lean, stretch, place, warmth, pattern; };
float hash(float2 p) { p = fract(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float band(float x, float a, float b, float s) { return smoothstep(a - s, a + s, x) * (1 - smoothstep(b - s, b + s, x)); }
fragment float4 paint(float4 pos [[position]], constant U& u [[buffer(0)]]) {
    float2 uv = pos.xy / u.size; float wide = u.size.x / u.size.y;
    // From the wall back to the window: undo the lean, the stretch and the shift.
    float2 q = float2((uv.x - .5 - u.place) * wide + (uv.y - .5) * u.lean, (uv.y - .5) / u.stretch);
    // The further down the wall, the further from the window, the softer the edge.
    float s = mix(.004, .055, u.softness) * (.6 + 1.1 * uv.y);
    float w = .56, h = .43, lit = 0;
    if (u.pattern < .5) {          // a blind: one tall window, slats and two cords
        float n = 15, y = (q.y + h) / (2 * h) * n, e = s / (2 * h) * n;
        float slat = band(fract(y), .27, .97, min(e, .34)); slat = mix(slat, .70, smoothstep(.22, .5, e));
        lit = band(q.x, -w, w, s) * band(q.y, -h, h, s) * slat;
        for (int i = -1; i < 2; i += 2) lit *= 1 - .75 * band(q.x, i * w * .55 - .004, i * w * .55 + .004, s * .7);
    } else {                       // a window with six panes
        float a = band(q.x, -w, w, s) * band(q.y, -h, h, s);
        for (int i = -1; i < 2; i += 2) a *= 1 - band(q.x, i * w / 3 - .014, i * w / 3 + .014, s);
        a *= 1 - band(q.y, -.014, .014, s); lit = a;
        if (u.pattern > 1.5) {     // and a branch in front of it, moving in the air
            float shade = 0;
            for (int b = 0; b < 3; b++) for (int n = 0; n < 13; n++) {
                float k = n / 12., r = hash(float2(n, b * 3.7 + 1)), sway = .012 * sin(u.time * .5 + k * 2 + b) + .006 * sin(u.time * 1.1 + n);
                float2 stem = float2(w * (1.1 - k * (1.25 + .25 * b)), -h * (1.05 - b * .42) + k * k * (.34 + .12 * b) + sway * k * 2);
                float2 d = q - stem; float ang = (fract(n * .5) < .25 ? .75 : -.95) + (r - .5) * .7 + sway * 7 + .5, ca = cos(ang), sa = sin(ang);
                d = float2(ca * d.x + sa * d.y, -sa * d.x + ca * d.y); float len = .062 + .03 * r; d.x += len * .9;
                float leaf = abs(d.y) - .024 * (1 - d.x * d.x / (len * len)); // a pointed oval
                shade = max(shade, smoothstep(s * .8, -s * .8, leaf) * step(abs(d.x), len));
            }
            lit *= 1 - shade * .9;
        }
    }
    float3 sun = mix(float3(1, .97, .90), float3(1, .66, .34), max(0., u.warmth)); sun = mix(sun, float3(.62, .76, 1), max(0., -u.warmth));
    float3 dark = mix(float3(.03, .035, .07), float3(.10, .04, .05), max(0., u.warmth));
    float shadeA = (1 - lit) * u.strength * .58, sunA = lit * u.strength * mix(.10, .24, abs(u.warmth));
    float grain = (hash(pos.xy) - .5) / 255;
    float3 c = dark * shadeA + sun * sunA; float a = shadeA + sunA;
    return float4(max(float3(0), c + grain * a), a);
}
"""
extension Light {
    func values(time: Float, strength k: Double, pattern: Pattern) -> [Float] { [time, Float(strength * k * 1.3), Float(softness), Float(lean), Float(stretch), Float(place), Float(warmth), Float(pattern.rawValue)] }
}
