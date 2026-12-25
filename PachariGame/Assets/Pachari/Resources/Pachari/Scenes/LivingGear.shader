// Draws a painted weapon or a piece of armor again with its light alive (LivingGear.cs): a shine, fire, frost, lightning, shadow, light that runs, a heart that beats. The light sits
// where the painter painted it (_Key finds that colour), everything new is made of squares as large as the picture's own, and where there is
// no effect every colour stays as it was painted. What flies away from it (embers, mist) is drawn by GearAir.cs. Places are counted in 256ths of the picture's height from its top left corner.
Shader "Hidden/Pachari/LivingGear"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Fields ("Where it glows", 2D) = "black" {}
        _Flow ("How far the light has to run", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 3.5
        #include "UnityCG.cginc"

        #define JOINTS 11
        sampler2D _MainTex, _Fields, _Flow;
        float4 _Size;                       // width and height in units, the free margin around it, time in seconds
        float4 _Kind;                       // size of a painted square (y), strength (z), flare of a hit (w, 0 to 1)
        float4 _Colour, _Bright, _Key;      // the light and its hottest part; the painted colour that glows and how far from it still counts
        float4 _Down;                       // where down is for the picture (xy); 1 when small things are drawn too (z); half the width of the glowing part (w)
        float4 _Line[24], _LineCount;       // the lines the glowing part follows, piece by piece; how many, and 1 when nothing glows beside them
        float4 _Way;                        // from the grip's end to the tip
        float4 _Now;                        // shine: where it is, how strong. Frost: how far the rime is, how strong
        float4 _More;                       // fire: how much of it climbs along the way; frost, storm: light that moves in it all the time; running light: how much a hit lights up the rest of it (x); shine: 1 when only what glows takes it (y); small in a list: 1 (z), and the level of the picture that is as small (w)
        float4 _Cord;                       // a string, from and to
        float4 _Joint[44], _Arc;            // four sparks that jump, eleven joints each; how bright each is. Or four roots: a joint has its half thickness (z), and 1 where a side shoot begins (w)
        float4 _Leaf[8];                    // leaves of the roots: where each hangs, and from there to its point
        float4 _Small;                      // small in a list: how strong the light around it is (x), one point of it (y), how much of that light goes round the parts that do not live (z); all 0 for the large form
        float4 _Star[2];                    // small stars: place, length of an arm in squares, how bright

        struct Input { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        Input Vert(appdata_img v) { Input o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

        float2 Whole() { return _Size.xy + 2.0 * _Size.z; }
        float2 PlaceOf(float2 uv) { return float2(uv.x, 1.0 - uv.y) * Whole() - _Size.z; }
        float4 Fields(float2 p) { float2 uv = (p + _Size.z) / Whole(); return tex2Dlod(_Fields, float4(uv.x, 1.0 - uv.y, 0.0, 0.0)); }
        float Flow(float2 p) { float2 uv = (p + _Size.z) / Whole(); return tex2Dlod(_Flow, float4(uv.x, 1.0 - uv.y, 0.0, 0.0)).x; }
        float4 Picture(float2 p)
        {
            float2 uv = p / _Size.xy;
            float4 colour = tex2Dlod(_MainTex, float4(saturate(uv.x), 1.0 - saturate(uv.y), 0.0, _More.w));
            if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0 || colour.a < 0.03) colour.a = 0.0; // also the dust around some pictures, too thin to be paint
            return colour;
        }

        float Chance(float x, float y, float z)
        {
            uint h = (uint)((int)x * 374761393 + (int)y * 668265263 + (int)z * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h = h ^ (h >> 16);
            return (float)(h & 0xFFFFFFu) / 16777216.0;
        }

        // Soft hills and valleys from 0 to 1.
        float Hills(float x, float y, float seed)
        {
            float cx = floor(x), cy = floor(y), fx = x - cx, fy = y - cy;
            fx = fx * fx * (3.0 - 2.0 * fx);
            fy = fy * fy * (3.0 - 2.0 * fy);
            return lerp(lerp(Chance(cx, cy, seed), Chance(cx + 1.0, cy, seed), fx), lerp(Chance(cx, cy + 1.0, seed), Chance(cx + 1.0, cy + 1.0, seed), fx), fy);
        }

        // How far from a line, and how far along it (0 to 1).
        float2 Off(float2 p, float2 from, float2 to)
        {
            float2 way = to - from;
            float along = saturate(dot(p - from, way) / max(dot(way, way), 0.01));
            return float2(length(p - from - way * along), along);
        }
        ENDHLSL

        // Once per picture: what glows (red) and which part of the picture the effect belongs to (green).
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Input input) : SV_Target
            {
                float2 p = PlaceOf(input.uv);
                float4 painted = Picture(p);
                float3 eye = LinearToGammaSpace(painted.rgb);
                float strong = max(eye.x, max(eye.y, eye.z)), near = 1e4;
                float glows = smoothstep(_Key.w, _Key.w * 0.45, length(eye / max(strong, 0.01) - _Key.xyz)) * smoothstep(0.4, 0.75, strong);
                for (int i = 0; i < (int)_LineCount.x; i++) near = min(near, Off(p, _Line[i].xy, _Line[i].zw).x);
                float own = painted.a * smoothstep(_Down.w, _Down.w * 0.85, near);
                float glowing = glows * lerp(painted.a, own, _LineCount.y);
                if (_Small.x > 0.0) own = max(own, _Small.z * painted.a); // in a list a little of its light goes round all of it: the living part alone can be two points wide
                return float4(glowing, own, 0.0, 1.0);
            }
            ENDHLSL
        }

        // Once per picture: the same with soft light around it. Red what glows, green its light, blue the light around the part, alpha the part.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Input input) : SV_Target
            {
                float2 p = PlaceOf(input.uv), sum = 0.0, all = 0.0;
                float4 here = Fields(p);
                float wide = _Small.x > 0.0 ? _Small.y : 1.0; // a small one needs a wider light, or it is not even a point wide
                for (int y = -7; y <= 7; y++)
                    for (int x = -7; x <= 7; x++)
                    {
                        float far = (float)(x * x + y * y);
                        float2 weight = float2(exp(-far / 18.0), exp(-far / 9.0));
                        sum += Fields(p + float2(x, y) * wide).xy * weight;
                        all += weight;
                    }
                sum /= all;
                return float4(here.x, saturate(sum.x * 1.6), sum.y, here.y);
            }
            ENDHLSL
        }

        // Every moment.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            // One small program for each kind of light: all in one took the graphics card 0.2 seconds, the first time a piece was shown on a PC.
            #pragma multi_compile_local_fragment SHINE FIRE FROST STORM SHADOW LIGHT ROOTS HEART GLINT
            #if defined(FIRE)
            #define KIND 1
            #elif defined(FROST)
            #define KIND 2
            #elif defined(STORM)
            #define KIND 3
            #elif defined(SHADOW)
            #define KIND 4
            #elif defined(LIGHT) || defined(ROOTS)
            #define KIND 5
            #elif defined(HEART)
            #define KIND 6
            #elif defined(GLINT)
            #define KIND 7
            #else
            #define KIND 0
            #endif
            #if defined(ROOTS)
            #define HASROOTS true
            #else
            #define HASROOTS false
            #endif

            float4 Over(float4 under, float3 colour, float alpha)
            {
                if (alpha < 0.004) return under;
                float whole = alpha + under.a * (1.0 - alpha);
                return float4((colour * alpha + under.rgb * under.a * (1.0 - alpha)) / whole, whole);
            }
            float4 Under(float4 over, float3 colour, float alpha)
            {
                float rest = alpha * (1.0 - over.a);
                if (rest < 0.004) return over;
                return float4((over.rgb * over.a + colour * rest) / (over.a + rest), over.a + rest);
            }
            float Steps(float x, float count) { return floor(saturate(x) * count + 0.5) / count; }

            // A band of light that runs from the grip to the tip, and a small star there when it arrives.
            float4 Shine(float2 p, float2 cell, float4 now, float4 field)
            {
                float2 way = _Way.zw - _Way.xy;
                float along = dot(p - _Way.xy, way) / dot(way, way);
                float band = saturate(1.0 - abs(along - _Now.x) / 0.13);
                now.rgb += _Bright.rgb * (field.a * lerp(1.0, field.r, _More.y) * Steps(band * band * (3.0 - 2.0 * band), 6.0) * _Now.y * _Kind.z * (0.22 + 1.1 * now.rgb));
                return now;
            }

            float4 Fire(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                float2 side = float2(_Down.y, -_Down.x), q = float2(dot(cell, side), dot(cell, _Down.xy));
                float breath = 0.5 + 0.5 * sin(t * 1.8), roam = Hills(q.x * 0.035, q.y * 0.035 + t * 0.4, 3.0);
                // On armor the glow also comes from below and runs up over it.
                float2 way = _Way.zw - _Way.xy;
                float climb = frac(dot(p - _Way.xy, way) / dot(way, way) * 0.55 - t * 0.22 + 0.12 * roam);
                float heat = lerp(0.6 * breath + 0.55 * roam, 1.15 * smoothstep(0.45, 0.9, climb) * smoothstep(1.0, 0.92, climb) + 0.2 * roam, _More.x) * _Kind.z;
                // The veins of the blade: a little darker when it breathes out, yellow when it breathes in.
                now.rgb *= 1.0 - (0.45 - 0.35 * _More.x) * field.r * saturate(0.8 - heat - flare);
                now.rgb += _Bright.rgb * (field.r * (0.5 * heat * heat + 0.8 * flare));
                now.rgb += _Colour.rgb * (field.g * now.a * (0.2 * heat + 0.5 * flare));
                if (_Down.z < 0.5) return now;
                // The hot air at the edge, and small tongues that climb from it.
                float4 there = Fields(cell);
                now = Under(now, _Colour.rgb, Steps(there.b * there.b * (0.5 + 0.5 * heat + 2.0 * flare), 10.0) * 0.6);
                float high = (Hills(q.x * 0.17, q.y * 0.1 + t * 2.1, 5.0) * 0.75 + Hills(q.x * 0.4, q.y * 0.2 + t * 3.4, 7.0) * 0.5 - 0.52 + 0.45 * flare) * 9.0;
                for (int k = 1; k <= 6; k++)
                {
                    if ((float)k > high) break;
                    if (Fields(cell + _Down.xy * (float)k * _Kind.y).a < (_Small.x > 0.0 ? 0.45 : 0.5)) continue;
                    float cool = (float)k / max(high, 1.0);
                    now = Under(now, lerp(_Bright.rgb, _Colour.rgb, saturate(cool * 1.5)), Steps(0.95 - 0.6 * cool, 5.0));
                    break;
                }
                return now;
            }

            float4 Frost(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                // Rime that creeps from the edge to the haft, ragged in front, and melts again behind it.
                float2 way = _Way.zw - _Way.xy;
                float at = dot(p - _Way.xy, way) / dot(way, way) + 0.3 * (Hills(p.x * 0.09, p.y * 0.09, 11.0) - 0.5) + 0.12 * (Hills(cell.x * 0.45, cell.y * 0.45, 13.0) - 0.5);
                float behind = _Now.x - at, rime = behind < 0.0 ? 0.0 : exp(-behind * 3.2), front = saturate(1.0 - abs(behind - 0.02) / 0.045);
                float grain = 0.45 + 0.55 * Chance(floor(cell.x / _Kind.y), floor(cell.y / _Kind.y), 17.0);
                float cold = field.r * _Now.y * _Kind.z;
                now.rgb = lerp(now.rgb, _Bright.rgb, saturate(cold * (0.38 * rime * grain + 0.6 * front)));
                now.rgb += _Colour.rgb * (field.g * now.a * (0.05 + 0.05 * sin(t * 1.3) + 0.15 * flare));
                // Light that wanders slowly through the ice.
                float deep = Hills(p.x * 0.028 + t * 0.32, p.y * 0.028 - t * 0.24, 19.0);
                now.rgb += _Colour.rgb * (field.r * _More.x * smoothstep(0.42, 0.85, deep));
                now.rgb = lerp(now.rgb * (1.0 + 0.7 * field.r * flare), _Bright.rgb, saturate(field.r * 0.3 * flare));
                return now;
            }

            // A bow's string: light runs along it from the middle to both ends.
            float4 Cord(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                float2 cord = Off(p, _Cord.xy, _Cord.zw);
                if (_Cord.x == _Cord.z || cord.x > 6.0) return now;
                float run = 0.5 + 0.5 * cos(abs(cord.y - 0.5) * 34.0 - t * 7.0), hum = (0.3 + 0.7 * run * run) * (0.75 + 0.25 * sin(t * 2.3)) * _Kind.z + flare;
                now.rgb += _Bright.rgb * (field.r * 0.8 * hum);
                if (_Down.z > 0.5) now = Under(now, KIND == 4 ? _Key.rgb * _Key.rgb : _Colour.rgb, Steps(pow(saturate(1.0 - Off(cell, _Cord.xy, _Cord.zw).x / 5.0), KIND == 2 ? 2.5 : 1.0) * 0.5 * hum, 8.0));
                return now;
            }

            float4 Storm(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                float calm = Hills(p.x * 0.03 - t * 0.5, p.y * 0.03 + t * 0.7, 29.0);
                float3 own = _LineCount.y > 0.5 ? _Key.rgb * _Key.rgb : _Colour.rgb; // painted veins glow in their own colour, only the sparks are of lightning
                now.rgb += own * (field.r * (0.7 * calm * _Kind.z + 1.2 * flare) + field.g * now.a * (0.12 * calm + 0.7 * flare));
                now.rgb += (_LineCount.y > 0.5 ? own : _Bright.rgb) * (field.r * (0.25 * calm * calm + 0.5 * flare));
                // A faint current runs to the tip all the time.
                float2 way = _Way.zw - _Way.xy;
                float current = frac(dot(p - _Way.xy, way) / dot(way, way) * 0.8 - t * 0.6 + 0.25 * calm);
                now.rgb += _Bright.rgb * (field.r * _More.x * smoothstep(0.55, 0.93, current) * smoothstep(1.0, 0.95, current));
                now = Cord(p, cell, now, field);
                if (_Down.z < 0.5) return now;
                float core = 0.0, rim = 0.0, light = 0.0;
                for (int i = 0; i < 4; i++)
                {
                    float bright = _Arc[i], near = 1e4;
                    if (bright < 0.01) continue;
                    for (int j = 0; j < JOINTS - 1; j++) near = min(near, Off(cell, _Joint[i * JOINTS + j].xy, _Joint[i * JOINTS + j + 1].xy).x);
                    core = max(core, bright * step(near, _Kind.y * 0.55));
                    rim = max(rim, bright * step(near, _Kind.y * 1.35));
                    if (i < 3) light = max(light, bright * exp(-near * near / 110.0));
                }
                now.rgb += _Colour.rgb * (light * now.a * 0.55);
                now = Over(now, _Colour.rgb, rim * 0.5);
                return Over(now, _Bright.rgb, core * 0.95);
            }

            // Painted stars that come and go, each in its own time.
            float4 Shadow(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                float beat = 0.5 + 0.5 * sin(t * 2.1 + 14.0 * Hills(p.x * 0.045, p.y * 0.045, 31.0));
                now.rgb += _Bright.rgb * (field.r * (1.1 * beat * beat * _Kind.z + 1.6 * flare));
                now.rgb += _Key.rgb * _Key.rgb * (field.g * now.a * (0.22 * beat * _Kind.z + 0.35 * flare));
                // Its one or two big stars: only their painted gold is lit.
                float gold = smoothstep(0.12, 0.4, now.r - now.b) * smoothstep(20.0, 12.0, min(length(p - _Way.xy), length(p - _Way.zw)));
                now.rgb += now.rgb * gold * (0.55 * (0.5 + 0.5 * sin(t * 1.5)) + 1.5 * flare);
                return now;
            }

            // Light that wells up at a few places and runs from there along what is painted for it, two waves of it in different steps.
            float Wave(float far, float t)
            {
                float a = frac((t * 58.0 - far) / 210.0), b = frac((t * 41.0 - far) / 147.0 + 0.4);
                a = max(exp(-a * 210.0 / 30.0), smoothstep(0.965, 1.0, a));
                b = max(exp(-b * 147.0 / 20.0), smoothstep(0.95, 1.0, b)) * 0.6;
                return max(a, b);
            }
            float4 Light(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w, far = Flow(p), heat = Wave(far, t) * _Kind.z, breath = 0.5 + 0.5 * sin(t * 1.4 - far * 0.02);
                now.rgb *= 1.0 - 0.38 * field.r * saturate(1.0 - 1.4 * heat - flare);
                now.rgb += _Bright.rgb * (field.r * (1.25 * heat + 0.06 * breath + 0.8 * flare));
                now.rgb += _Colour.rgb * (field.g * now.a * (0.85 * heat + 0.04 * breath + 0.4 * flare));
                now.rgb += _Colour.rgb * (field.a * _More.x * flare * (0.1 + 1.2 * now.rgb)); // a hit lights up all of it
                if (_Down.z < 0.5) return now;
                now = Under(now, _Colour.rgb, Steps(pow(Fields(cell).b, 2.2) * _More.x * flare, 12.0) * 0.45);
                return Under(now, _Colour.rgb, Steps(Fields(cell).g * (1.3 * Wave(Flow(cell), t) * _Kind.z + 0.03 + flare), 10.0) * 0.7);
            }

            // Two beats close together, then a long rest. It starts in the heart and runs outwards.
            float Beat(float x)
            {
                float a = x, b = x - 0.34;
                return max(saturate(a / 0.07) * exp(-max(a - 0.07, 0.0) * 5.0), b < 0.0 ? 0.0 : 0.7 * saturate(b / 0.07) * exp(-max(b - 0.07, 0.0) * 4.0));
            }
            float4 Heart(float2 p, float2 cell, float4 now, float4 field)
            {
                const float Slow = 2.1;
                float t = _Size.w, flare = _Kind.w, far = length(p - _Way.xy);
                float beat = Beat(frac((t - far / 330.0) / Slow) * Slow) * _Kind.z, inside = smoothstep(32.0, 16.0, far);
                now.rgb *= 1.0 - 0.42 * field.r * saturate(1.0 - 1.3 * beat - flare);
                now.rgb += _Colour.rgb * (field.r * (0.75 * beat + 0.7 * flare) + field.g * now.a * 0.22 * beat);
                now.rgb += _Bright.rgb * (field.r * beat * beat * (0.04 + 0.6 * inside));
                if (_Down.z < 0.5) return now;
                float4 there = Fields(cell);
                float outer = Beat(frac((t - length(cell - _Way.xy) / 330.0) / Slow) * Slow) * _Kind.z;
                return Under(now, _Colour.rgb, Steps(there.b * there.b * (0.06 + 1.5 * outer + 1.5 * flare), 12.0) * 0.5);
            }

            // The quiet one: its colour breathes a little.
            float4 Glint(float2 p, float2 cell, float4 now, float4 field)
            {
                float breath = 0.5 + 0.5 * sin(_Size.w * 1.3 + 5.0 * Hills(p.x * 0.03, p.y * 0.03, 37.0));
                now.rgb *= 1.0 - 0.34 * field.r * (1.0 - breath) * _Kind.z;
                now.rgb += _Bright.rgb * (field.r * 0.5 * breath * breath * _Kind.z) + _Colour.rgb * (field.g * now.a * 0.2 * breath * breath * _Kind.z);
                return now;
            }

            // They come out from under the rim: bark with a light edge above and shade below, thinner and thinner, with pointed leaves. All of it has a dark rim.
            float4 Roots(float2 cell, float4 now)
            {
                float2 light = normalize(float2(-0.55, 0.0) - _Down.xy);
                float whole = 1e4;
                for (int k = 0; k < 8; k++)
                {
                    float size = length(_Leaf[k].zw);
                    if (size < 4.0) continue;
                    float2 way = _Leaf[k].zw / size, from = cell - _Leaf[k].xy;
                    float along = dot(from, way) / size, across = dot(from, float2(way.y, -way.x));
                    float edge = along < 0.0 || along > 1.0 ? length(from - way * size * saturate(along)) : abs(across) - size * 0.8 * (1.0 - along) * sqrt(along);
                    whole = min(whole, edge);
                    if (edge > 0.0) continue;
                    float3 green = across * dot(float2(way.y, -way.x), light) > 0.0 ? float3(0.4, 0.58, 0.015) : float3(0.075, 0.21, 0.004);
                    if (abs(across) < _Kind.y * 0.5 && along < 0.8) green = float3(0.72, 0.87, 0.05);
                    now = Under(now, green, 1.0);
                }
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < JOINTS - 1; j++)
                    {
                        float4 a = _Joint[i * JOINTS + j], b = _Joint[i * JOINTS + j + 1];
                        if (b.w > 0.5 || a.z <= 0.0) continue;
                        float2 off = Off(cell, a.xy, b.xy);
                        float wide = lerp(a.z, b.z, off.y);
                        whole = min(whole, off.x - wide);
                        if (off.x > wide) continue;
                        float lit = dot(cell - lerp(a.xy, b.xy, off.y), light) / max(wide, 1.0) + 0.35 * (Chance(floor(cell.x / _Kind.y / 2.0), floor(cell.y / _Kind.y / 2.0), 43.0) - 0.5);
                        now = Under(now, lit > 0.25 ? float3(0.62, 0.13, 0.04) : lit > -0.4 ? float3(0.29, 0.04, 0.013) : float3(0.1, 0.012, 0.005), 1.0);
                    }
                return whole < _Kind.y ? Under(now, float3(0.02, 0.005, 0.002), 1.0) : now;
            }

            // In a list a piece is small and its square dark. So light goes round behind it all the time, slowly, and its own edge and what glows on it take part.
            float4 InAList(float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, roam = smoothstep(0.38, 0.72, Hills(cell.x * 0.026 + t * 0.55, cell.y * 0.026 - t * 0.38, 53.0));
                float live = (0.22 + 0.12 * sin(t * 1.9) + 1.15 * roam) * _Small.x;
                float3 light = lerp(_Colour.rgb, _Bright.rgb, 0.05 + 0.2 * roam);
                float s = _Small.y; // only its outermost point is lit, so the paint inside stays as dark as it is
                float edge = 1.0 - min(min(Picture(cell + float2(s, 0.0)).a, Picture(cell - float2(s, 0.0)).a), min(Picture(cell + float2(0.0, s)).a, Picture(cell - float2(0.0, s)).a));
                now.rgb += light * (now.a * edge * (0.35 + 0.65 * field.a) * 0.55 * live) + _Bright.rgb * (field.r * 0.4 * live);
                return Under(now, light, Steps(field.b * sqrt(field.b) * 1.7 * live, 12.0) * 0.85);
            }

            float4 Stars(float2 cell, float4 now)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (_Star[i].w <= 0.0) continue;
                    float2 far = abs(cell - (floor(_Star[i].xy / _Kind.y) + 0.5) * _Kind.y) / _Kind.y;
                    float star = max(far.x < 0.5 ? 1.0 - far.y / _Star[i].z : 0.0, far.y < 0.5 ? 1.0 - far.x / _Star[i].z : 0.0);
                    if (_Star[i].z > 5.0 && far.x < 1.5 && far.y < 1.5) star = max(star, 0.45);
                    now = Over(now, _Bright.rgb, Steps(star, _Star[i].z) * _Star[i].w);
                }
                return now;
            }

            float4 Frag(Input input) : SV_Target
            {
                float2 p = PlaceOf(input.uv), cell = (floor(p / _Kind.y) + 0.5) * _Kind.y;
                float4 now = Picture(p), field = Fields(p);
                // Where nothing is painted its colour still shows at the soft edge of what is drawn there.
                if (min(p.x, p.y) < 0.0 || p.x > _Size.x || p.y > _Size.y) now.rgb = HASROOTS ? float3(0.02, 0.007, 0.004) : _Colour.rgb; // roots have a dark rim
                if (KIND == 0) now = Shine(p, cell, now, field);
                else if (KIND == 1) now = Fire(p, cell, now, field);
                else if (KIND == 2) now = Frost(p, cell, now, field);
                else if (KIND == 3) now = Storm(p, cell, now, field);
                else if (KIND == 4) now = Shadow(p, cell, now, field);
                else if (KIND == 5) now = Light(p, cell, now, field);
                else if (KIND == 6) now = Heart(p, cell, now, field);
                else now = Glint(p, cell, now, field);
                if (KIND != 3) now = Cord(p, cell, now, field);
                if (HASROOTS && _Down.z > 0.5) now = Roots(cell, now);
                if (_Small.x > 0.0) now = InAList(cell, now, field);
                now = Stars(cell, now);
                // Whatever comes near the rim of the drawing fades: nothing is ever cut off.
                float2 rim = min(p + _Size.z, _Size.xy + _Size.z - p);
                now.a *= smoothstep(1.0, 13.0, min(rim.x, rim.y));
                return float4(saturate(now.rgb) * (_More.z > 0.5 ? now.a : 1.0), now.a); // in a shared texture with its alpha in the colour, so that smoke mixes right
            }
            ENDHLSL
        }

        // Once per picture, for light that runs: the wells are at the start, everything else is far away.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _Well[8], _Reach;
            float4 Frag(Input input) : SV_Target
            {
                float2 p = PlaceOf(input.uv);
                float near = 1e4;
                for (int i = 0; i < (int)_Reach.x; i++) near = min(near, length(p - _Well[i].xy));
                return near < 4.0 ? near : 8000.0;
            }
            ENDHLSL
        }

        // Then many times: the shortest way from any place close by. What is painted for the light is three times as fast as the rest.
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _Reach;
            float4 Frag(Input input) : SV_Target
            {
                float2 p = PlaceOf(input.uv);
                float best = Flow(p), slow = lerp(3.0, 1.0, smoothstep(0.15, 0.5, Fields(p).r)) * _Reach.y;
                for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 2; x++)
                        best = min(best, Flow(p + float2(x, y) * _Reach.y) + length(float2(x, y)) * slow);
                return best;
            }
            ENDHLSL
        }

        // What comes loose from a small one (GearAir.DrawInto): smoke and cold air behind it, then squares over it. Its alpha is in its colour.
        Pass
        {
            Blend OneMinusDstAlpha One
            HLSLPROGRAM
            #pragma vertex Fly
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Bit { float4 vertex : POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; float2 at : TEXCOORD1; };
            struct Seen { float4 pos : SV_POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; float2 at : TEXCOORD1; };
            Seen Fly(Bit v) { Seen o; o.pos = UnityObjectToClipPos(v.vertex); o.colour = float4(GammaToLinearSpace(v.colour.rgb), v.colour.a); o.uv = v.uv; o.at = v.at; return o; }
            float4 Frag(Seen input) : SV_Target
            {
                float4 now = tex2D(_MainTex, input.uv) * input.colour;
                float2 rim = min(input.at, _Size.xy - input.at);
                now.a *= smoothstep(2.0, 14.0, min(rim.x, rim.y));
                return float4(now.rgb * now.a, now.a);
            }
            ENDHLSL
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Fly
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Bit { float4 vertex : POSITION; float4 colour : COLOR; float2 uv : TEXCOORD0; float2 at : TEXCOORD1; };
            struct Seen { float4 pos : SV_POSITION; float4 colour : COLOR; float2 at : TEXCOORD1; };
            Seen Fly(Bit v) { Seen o; o.pos = UnityObjectToClipPos(v.vertex); o.colour = float4(GammaToLinearSpace(v.colour.rgb), v.colour.a); o.at = v.at; return o; }
            float4 Frag(Seen input) : SV_Target
            {
                float2 rim = min(input.at, _Size.xy - input.at);
                float alpha = input.colour.a * smoothstep(2.0, 14.0, min(rim.x, rim.y));
                return float4(input.colour.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
