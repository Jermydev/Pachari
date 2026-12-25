// Draws a painted weapon or a piece of armor again with its light alive (LivingGear.cs): a shine, fire, frost, lightning or shadow. The light sits
// where the painter painted it (_Key finds that colour), everything new is made of squares as large as the picture's own, and where there is
// no effect every colour stays as it was painted. Places are counted in 256ths of the picture's height from its top left corner.
Shader "Hidden/Pachari/LivingGear"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Fields ("Where it glows", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 3.5
        #include "UnityCG.cginc"

        #define JOINTS 11
        sampler2D _MainTex, _Fields;
        float4 _Size;                       // width and height in units, the free margin around it, time in seconds
        float4 _Kind;                       // GearGlow, size of a painted square, strength, flare of a hit (0 to 1)
        float4 _Colour, _Bright, _Key;      // the light and its hottest part; the painted colour that glows and how far from it still counts
        float4 _Down;                       // where down is for the picture (xy); 1 when small things are drawn too (z); half the width of the glowing part (w)
        float4 _Line[24], _LineCount;       // the lines the glowing part follows, piece by piece
        float4 _Way;                        // from the grip's end to the tip
        float4 _Now;                        // shine: where it is, how strong, the glint. Frost: how far the rime is, how strong
        float4 _More;                       // fire: how much of it climbs along the way; shine: 1 when only what glows takes it, 1 when there is no star at its end
        float4 _Cord;                       // a string, from and to
        float4 _Joint[44], _Arc;            // four sparks that jump, eleven joints each; how bright each is
        float4 _Spark[32], _SparkColour[32], _SparkCount; // x, y, half its size, how much of it is seen; its colour, 1 for a small star

        struct Input { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        Input Vert(appdata_img v) { Input o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

        float2 Whole() { return _Size.xy + 2.0 * _Size.z; }
        float2 PlaceOf(float2 uv) { return float2(uv.x, 1.0 - uv.y) * Whole() - _Size.z; }
        float4 Fields(float2 p) { float2 uv = (p + _Size.z) / Whole(); return tex2Dlod(_Fields, float4(uv.x, 1.0 - uv.y, 0.0, 0.0)); }
        float4 Picture(float2 p)
        {
            float2 uv = p / _Size.xy;
            float4 colour = tex2Dlod(_MainTex, float4(saturate(uv.x), 1.0 - saturate(uv.y), 0.0, 0.0));
            if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) colour.a = 0.0;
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
                return float4(glows * painted.a, own, 0.0, 1.0);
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
                for (int y = -7; y <= 7; y++)
                    for (int x = -7; x <= 7; x++)
                    {
                        float far = (float)(x * x + y * y);
                        float2 weight = float2(exp(-far / 18.0), exp(-far / 9.0));
                        sum += Fields(p + float2(x, y)).xy * weight;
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
                float2 far = abs(cell - (floor(_Way.zw / _Kind.y) + 0.5) * _Kind.y) / _Kind.y;
                float star = max(far.x < 0.5 ? 1.0 - far.y / 4.0 : 0.0, far.y < 0.5 ? 1.0 - far.x / 4.0 : 0.0);
                return Over(now, _Bright.rgb, Steps(star, 4.0) * _Now.z * (1.0 - _More.z));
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
                    if (Fields(cell + _Down.xy * (float)k * _Kind.y).a < 0.5) continue;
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
                now.rgb = lerp(now.rgb * (1.0 + 0.7 * field.r * flare), _Bright.rgb, saturate(field.r * 0.3 * flare));
                if (_Down.z < 0.5) return now;
                // Mist that comes out of the ice and sinks: it is thickest under it and gone a hand below.
                float2 side = float2(_Down.y, -_Down.x), q = float2(dot(cell, side), dot(cell, _Down.xy));
                float thick = 0.0;
                for (int k = 0; k < 10; k++)
                {
                    float2 from = cell - _Down.xy * (float)k * 3.8 + side * (sin(q.y * 0.07 - t * 0.8) * (float)k);
                    float4 there = Fields(from);
                    thick += saturate(there.g * there.b * 4.0) * (1.0 - (float)k * 0.1) * 0.24;
                }
                float puffs = Hills(q.x * 0.1 + 0.5 * sin(t * 0.3 + q.y * 0.05), q.y * 0.045 - t * 0.5, 19.0) * 0.55 + Hills(q.x * 0.21, q.y * 0.1 - t * 0.9, 23.0) * 0.45;
                float mist = saturate(thick) * smoothstep(0.12 - 0.1 * flare, 0.95, puffs) * (0.52 + 0.4 * flare) * _Kind.z;
                mist *= smoothstep(0.02, 0.4, mist); // thin at the end, without a line where it stops
                now = Over(now, _Bright.rgb, Steps(mist, 16.0) * 0.16 * now.a);
                return Under(now, lerp(_Colour.rgb, _Bright.rgb, 0.3), Steps(mist, 16.0));
            }

            float4 Storm(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                float calm = Hills(p.x * 0.03 - t * 0.5, p.y * 0.03 + t * 0.7, 29.0);
                now.rgb += _Colour.rgb * (field.r * (0.7 * calm * _Kind.z + 1.2 * flare) + field.g * now.a * (0.12 * calm + 0.7 * flare));
                now.rgb += _Bright.rgb * (field.r * (0.25 * calm * calm + 0.5 * flare));
                // The string: light runs along it from the middle to both ends.
                float2 cord = Off(p, _Cord.xy, _Cord.zw);
                if (_Cord.x != _Cord.z && cord.x < 6.0)
                {
                    float run = 0.5 + 0.5 * cos(abs(cord.y - 0.5) * 34.0 - t * 7.0), hum = (0.3 + 0.7 * run * run) * (0.75 + 0.25 * sin(t * 2.3)) * _Kind.z + flare;
                    now.rgb += _Bright.rgb * (field.r * 0.8 * hum);
                    if (_Down.z > 0.5) now = Under(now, _Colour.rgb, Steps(saturate(1.0 - Off(cell, _Cord.xy, _Cord.zw).x / 5.0) * 0.5 * hum, 8.0));
                }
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

            // Dark smoke that comes out at the edges, creeps in over them and rises; painted stars that come and go, each in its own time.
            float4 Shadow(float2 p, float2 cell, float4 now, float4 field)
            {
                float t = _Size.w, flare = _Kind.w;
                float beat = 0.5 + 0.5 * sin(t * 2.1 + 14.0 * Hills(p.x * 0.045, p.y * 0.045, 31.0));
                now.rgb += _Bright.rgb * (field.r * (1.1 * beat * beat * _Kind.z + 1.6 * flare));
                now.rgb += _Key.rgb * _Key.rgb * (field.g * now.a * (0.22 * beat * _Kind.z + 0.35 * flare));
                // The star on the chest: only its painted gold is lit.
                float gold = smoothstep(0.12, 0.4, now.r - now.b) * smoothstep(20.0, 12.0, length(p - _Way.xy));
                now.rgb += now.rgb * gold * (0.55 * (0.5 + 0.5 * sin(t * 1.5)) + 1.5 * flare);
                if (_Down.z < 0.5) return now;
                float2 side = float2(_Down.y, -_Down.x), q = float2(dot(cell, side), dot(cell, _Down.xy));
                float thick = 0.0;
                for (int k = 0; k < 9; k++)
                {
                    float2 from = cell + _Down.xy * ((float)k * 3.8 - 9.0) + side * (sin(q.y * 0.09 + t * 0.9 + q.x * 0.03) * (float)k * 1.1);
                    float edge = Fields(from).b;
                    thick += edge * (1.0 - edge) * 4.0 * (1.0 - (float)k * 0.1) * 0.42;
                }
                float curls = Hills(q.x * 0.07 + 0.6 * sin(q.y * 0.05 + t * 0.4), q.y * 0.06 + t * 0.42, 33.0) * 0.6 + Hills(q.x * 0.16 - t * 0.15, q.y * 0.13 + t * 0.8, 37.0) * 0.4;
                float smoke = saturate(thick) * smoothstep(0.34 - 0.2 * flare, 0.72, curls) * _Kind.z;
                smoke *= smoothstep(0.02, 0.35, smoke);
                float3 colour = lerp(_Colour.rgb * 0.3, _Colour.rgb, Steps(smoothstep(0.45, 0.85, curls) + 0.5 * flare, 5.0));
                now = Over(now, colour, Steps(smoke, 16.0) * 0.75 * now.a);
                return Under(now, colour, Steps(smoke, 16.0) * 0.85);
            }

            float4 Frag(Input input) : SV_Target
            {
                float2 p = PlaceOf(input.uv), cell = (floor(p / _Kind.y) + 0.5) * _Kind.y;
                float4 now = Picture(p), field = Fields(p);
                // Where nothing is painted its colour still shows at the soft edge of what is drawn there.
                if (min(p.x, p.y) < 0.0 || p.x > _Size.x || p.y > _Size.y) now.rgb = _Colour.rgb;
                if (_Kind.x < 0.5) now = Shine(p, cell, now, field);
                else if (_Kind.x < 1.5) now = Fire(p, cell, now, field);
                else if (_Kind.x < 2.5) now = Frost(p, cell, now, field);
                else if (_Kind.x < 3.5) now = Storm(p, cell, now, field);
                else now = Shadow(p, cell, now, field);
                for (int i = 0; i < (int)_SparkCount.x; i++)
                {
                    float4 spark = _Spark[i];
                    float2 far = abs(p - spark.xy);
                    if (max(far.x, far.y) > spark.z) continue;
                    if (_SparkColour[i].w > 0.5 && min(far.x, far.y) > _Kind.y * 0.5) continue;
                    now = Over(now, _SparkColour[i].rgb, spark.w);
                }
                // Whatever comes near the rim of the drawing fades: nothing is ever cut off.
                float2 rim = min(p + _Size.z, _Size.xy + _Size.z - p);
                now.a *= smoothstep(1.0, 13.0, min(rim.x, rim.y));
                return float4(saturate(now.rgb), now.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
