shader_type canvas_item;

uniform float u_anim_enabled = 1.0;
uniform float u_danger_level = 0.0;
uniform float u_sweep_strength = 0.14;
uniform float u_sparkle_strength = 0.12;
uniform float u_vignette_strength = 0.22;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

void fragment() {
    vec2 uv = UV;
    vec4 base = texture(TEXTURE, uv);
    vec3 col = base.rgb;

    if (u_anim_enabled > 0.5) {
        // Gentle diagonal glossy arcade light sweep
        float diag = uv.x * 0.85 + uv.y * 0.55;
        float sweep_pos = fract(TIME * 0.14) * 2.2 - 0.5;
        float band = smoothstep(0.24, 0.0, abs(diag - sweep_pos));
        float band2 = smoothstep(0.08, 0.0, abs(diag - (sweep_pos - 0.16)));
        vec3 sweep_col = mix(vec3(0.20, 0.88, 1.0), vec3(0.95, 0.35, 0.92), clamp(uv.x, 0.0, 1.0));
        col += sweep_col * (band * 0.65 + band2 * 0.55) * u_sweep_strength;

        // Soft drifting arcade starlight dust (outer margins stronger so center stays readable)
        float edge_mask = smoothstep(0.18, 0.52, abs(uv.x - 0.5));
        vec2 grid_uv = uv * vec2(14.0, 8.0) + vec2(0.0, -TIME * 0.22);
        vec2 cell = floor(grid_uv);
        vec2 f = fract(grid_uv) - 0.5;
        float rnd = hash21(cell);
        if (rnd > 0.72) {
            vec2 offset = vec2(hash21(cell + 17.3) - 0.5, hash21(cell + 31.7) - 0.5) * 0.5;
            float d = length(f - offset);
            float twinkle = 0.5 + 0.5 * sin(TIME * (2.2 + rnd * 2.5) + rnd * 25.0);
            float spark = smoothstep(0.13, 0.0, d) * twinkle;
            vec3 sp_col = mix(vec3(0.45, 0.95, 1.0), vec3(1.0, 0.88, 0.42), fract(rnd * 7.3));
            col += sp_col * spark * u_sparkle_strength * (0.35 + 0.65 * edge_mask);
        }
    }

    // Subtle vignette framing
    vec2 centered = (uv - 0.5) * vec2(1.0, 1.05);
    float vig = smoothstep(0.42, 0.86, length(centered));
    col *= 1.0 - vig * u_vignette_strength;

    // R15 Danger red pulsing edge wash synchronized with BoardRenderer danger state
    if (u_danger_level > 0.01) {
        float pulse = u_anim_enabled > 0.5
            ? (0.55 + 0.45 * sin(TIME * mix(5.0, 11.5, u_danger_level)))
            : 0.7;
        float border_dist = max(abs(uv.x - 0.5) * 2.0, abs(uv.y - 0.5) * 2.0);
        float edge_glow = smoothstep(0.55, 1.03, border_dist);
        vec3 danger_col = vec3(1.0, 0.16, 0.28);
        col = mix(col, danger_col, clamp(edge_glow * u_danger_level * pulse * 0.48, 0.0, 0.55));
    }

    COLOR = vec4(col, base.a);
}
