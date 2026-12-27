// Draws a painted background again with its water, plants, clouds and flames moved (LivingPicture.cs). Every colour comes from
// the picture itself, moved by whole pixels of it, so it stays as crisp as it was painted. The mask says which part moves how.
Shader "Hidden/Pachari/LivingPicture"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Mask ("Mask", 2D) = "black" {}
        _Behind ("What is behind the pieces", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            // Rain, comets and shooting stars: only for the few pictures that have them. The others never load that code.
            #pragma multi_compile_local_fragment _ OPEN_SKY
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Mask, _Behind;
            float4 _Size;                                    // width, height, size of a painted pixel, time in seconds
            float4 _ZoneA[12], _ZoneB[12], _ZoneC[12], _ZoneD[12]; // what each part does, see MoveZone
            float4 _LightA[24], _LightB[24];                 // x, y, radius, strength now; colour
            float4 _LightCount;                              // lights, pieces, and 1 for a picture with nothing around it (a house): it keeps its holes; painted lights
            float4 _PieceA[30], _PieceB[30], _PieceC[30];    // cut out things that swing or bend, see ScenePiece
            float4 _VeilA[2], _VeilB[2], _VeilC[2];          // mist or rays, see SceneVeil
            float4 _GlowA[24], _GlowB[24], _GlowC[24];          // the painted light around a lantern: x, y, radius, inner radius; how much brighter it made the wall, its curve; x and y now
            float4 _BandA[16], _BandB[16];                       // from top to bottom: the first and last light, painted light and piece that reach there

            float4 _RainA, _RainB, _RainC;                   // rain under a drifting cloud, see SceneRain
            float4 _Stars, _StarColour, _StarA[2], _StarB[2]; // shooting stars that fly now, see SceneStars

            struct Input { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Input Vert(appdata_img v) { Input o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

            // Places are counted in the picture's pixels from its top left corner.
            float2 Place(float2 at) { return float2((at.x + 0.5) / _Size.x, 1.0 - (at.y + 0.5) / _Size.y); }
            float3 Picture(float2 at) { return tex2Dlod(_MainTex, float4(Place(clamp(at, float2(0.0, 0.0), _Size.xy - 1.0)), 0.0, 0.0)).rgb; }
            float Solid(float2 at) { return _LightCount.z > 0.5 ? tex2Dlod(_MainTex, float4(Place(clamp(at, float2(0.0, 0.0), _Size.xy - 1.0)), 0.0, 0.0)).a : 1.0; }
            float3 MaskAt(float2 at) { return tex2Dlod(_Mask, float4(Place(clamp(at, float2(0.0, 0.0), _Size.xy - 1.0)), 0.0, 0.0)).rgb; }
            // Where nothing lies before the sky: rain and shooting stars are seen only there.
            float OpenAt(float2 at) { return 1.0 - tex2Dlod(_Mask, float4(Place(clamp(at, float2(0.0, 0.0), _Size.xy - 1.0)), 0.0, 0.0)).a; }
            // Behind a piece: what is seen when it swings aside, and in the last place which piece this pixel belongs to.
            float4 BehindAt(float2 at) { return tex2Dlod(_Behind, float4(Place(clamp(at, float2(0.0, 0.0), _Size.xy - 1.0)), 0.0, 0.0)); }

            // core begin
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

            float Bright(float3 colour) { return max(colour.x, max(colour.y, colour.z)); }
            float ZoneOf(float3 mask) { return floor(mask.x * 15.0 + 0.5); }

            // Where a pixel takes its colour from: whole pixels away, and never out of its own part of the picture. So a rock
            // or a dock beside the water stands still and leaves no trace in it.
            float2 From(float2 at, float2 by, float zone)
            {
                float2 whole = floor(by + 0.5);
                if (ZoneOf(MaskAt(at + whole)) == zone) return at + whole;
                whole = floor(by * 0.5 + 0.5);
                if (ZoneOf(MaskAt(at + whole)) == zone) return at + whole;
                return at;
            }

            // The picture pulled along by "way", over and over: two copies, half a round apart, take turns.
            float3 Pulled(float2 at, float2 way, float rounds, float2 bent, float zone)
            {
                float turn = frac(rounds), other = frac(rounds + 0.5);
                float3 one = Picture(From(at, bent - way * (turn - 0.5), zone)), two = Picture(From(at, bent - way * (other - 0.5), zone));
                return lerp(one, two, smoothstep(0.15, 0.85, abs(turn * 2.0 - 1.0)));
            }

            float3 Water(float2 at, float zone, float weight, float4 a, float4 b, float4 c, float4 d)
            {
                // Seen from the side: far waves are small and close together, near ones large.
                float steep = 0.78 / max(c.y - c.x, 1.0), near = clamp(0.22 + steep * (at.y - c.x), 0.22, 1.3);
                float u = (at.x - _Size.x * 0.5) / near, v = log(near) / steep, t = _Size.w * a.w;
                float bend = 0.6 * sin(6.2832 * v / b.y + t + 1.5 * sin(6.2832 * u / b.x + t * 0.35)) + 0.4 * sin(14.6 * v / b.y - t * 1.3 + 4.0 * u / b.x);
                float lift = sin(5.0 * u / b.x + 2.0 * v / b.y + t * 0.7);
                float3 colour = Picture(From(at, float2(a.y * near * bend, a.z * near * lift) * weight, zone));
                // Crests: flat lines of light, a little bent, that travel with the water and thin out at their ends.
                float rows = v / (b.y * 0.5) + 0.7 * Hills(u / (b.x * 0.6) + 3.0, v / b.y - t * 0.15, 3.0) + t * 0.05, row = floor(rows);
                float there = smoothstep(0.52, 0.8, Hills((u - _Size.w * c.z) / (b.x * 0.3) + row * 17.3, row + t * 0.08, 5.0));
                float thin = max(0.13 * there, 0.55 / (b.y * 0.5 * near)), crest = there * step(abs(rows - row - 0.5), thin);
                float hollow = smoothstep(0.4, 0.15, Hills((u - _Size.w * c.z * 0.5) / (b.x * 0.5), v / (b.y * 0.8) + t * 0.1, 7.0));
                colour = colour * (1.0 + weight * b.z * (1.4 * crest - 0.4 * hollow)) + d.xyz * (weight * b.z * crest * (0.4 + 0.6 * near));
                // What shines in the picture glitters.
                float glitter = Hills(floor(at.x / 3.0) * 0.9, floor(at.y / 2.0) * 1.7 + _Size.w * 1.6, 9.0);
                return colour * (1.0 + weight * d.w * smoothstep(0.08, 0.4, Bright(colour)) * (glitter * 2.0 - 0.9));
            }

            float3 Sway(float2 at, float zone, float weight, float4 a, float4 b, float4 c)
            {
                // A picture painted in big pixels: each of them moves as a whole.
                float2 spot = at;
                if (_Size.z > 1.5)
                {
                    spot = floor((floor(at / _Size.z) + 0.5) * _Size.z);
                    float3 here = MaskAt(spot);
                    weight = ZoneOf(here) == zone ? here.y : 0.0;
                }
                float t = _Size.w * a.w, along = spot.x * b.x + spot.y * b.y;
                float gust = Hills(spot.x * 0.008 - _Size.w * 0.22, spot.y * 0.004, 7.0);
                float bend = (0.6 * sin(t + along) + 0.4 * sin(t * 0.43 + along * 1.9 + 1.7)) * (1.0 - c.z + 2.0 * c.z * gust) + c.z * (gust - 0.5);
                float3 colour = Picture(From(at, float2(a.y * bend, a.z * sin(t * 0.8 + along * 1.3)) * weight, zone));
                return colour * (1.0 + b.z * bend * weight);
            }

            // A plant in the wind: all of it leans to one side at a time, the more the farther from its root. Which plant a pixel belongs to stands
            // in the mask, so no two are in step. It takes its colour only from itself: what stands beside it is not pulled along.
            float3 Bend(float2 at, float zone, float weight, float plant, float4 a, float4 b)
            {
                float own = 6.2832 * Chance(plant, 3.0, 61.0), beat = _Size.w * 6.2832 / (a.w * (0.85 + 0.35 * Chance(plant, 5.0, 63.0)));
                float wind = Hills(_Size.w * 0.19 + 0.6 * Chance(plant, 7.0, 65.0), 0.5, 67.0);
                float lean = (0.62 * sin(beat + own) + 0.38 * sin(beat * 0.43 + own * 1.7)) * (0.45 + 0.55 * wind) + 0.3 * (wind - 0.5);
                float from = at.x - a.y * lean * weight * sqrt(weight), left = floor(from), part = saturate((from - left - 0.5) * 2.0 + 0.5);
                float3 one = MaskAt(float2(left, at.y)), two = MaskAt(float2(left + 1.0, at.y));
                float3 colour = Picture(at);
                float3 near = ZoneOf(one) == zone && abs(one.z - plant) < 0.002 ? Picture(float2(left, at.y)) : colour, next = ZoneOf(two) == zone && abs(two.z - plant) < 0.002 ? Picture(float2(left + 1.0, at.y)) : colour;
                return lerp(near, next, part) * (1.0 + b.z * lean * weight);
            }

            float3 Drift(float2 at, float zone, float weight, float4 a, float4 b)
            {
                float2 way = a.yz;
                float rounds = _Size.w * a.w / max(length(way), 1.0) + 0.6 * Hills(at.x * 0.003, at.y * 0.005, 11.0);
                float2 roll = float2(Hills(at.x * b.x - _Size.w * 0.07, at.y * b.x * 1.6 + _Size.w * 0.11, 13.0), Hills(at.x * b.x + 30.0, at.y * b.x * 1.6 - _Size.w * 0.13, 17.0)) - 0.5;
                float3 colour = Pulled(at, way * weight, rounds, roll * (2.0 * b.y * weight), zone);
                float light = Hills(at.x * 0.013 - _Size.w * a.w * 0.016, at.y * 0.03, 19.0) - 0.5;
                return colour * (1.0 + b.z * light * weight);
            }

            // As bright as a flame (for the eye, not in light).
            bool Burns(float3 colour) { return dot(sqrt(colour), float3(0.3, 0.59, 0.11)) > 0.38; }

            float3 Flame(float2 at, float zone, float weight, float4 a, float4 b, float4 c)
            {
                // Tongues that climb, thin out and fall back, in whole painted pixels. At the bottom the fire stands on its coals.
                float size = b.w > 0.5 ? b.w : _Size.z;
                float2 cell = floor((at - c.zw) / size), middle = floor((cell + 0.5) * size + c.zw);
                float3 here = MaskAt(middle);
                weight = ZoneOf(here) == zone ? here.y : 0.0;
                float t = _Size.w * a.w, high = saturate((c.y - middle.y) / (c.y - c.x));
                float lean = Hills(cell.x * b.x * 0.5 + 9.0, cell.y * b.y + t, 21.0) * 1.2 + Hills(cell.x * b.x, cell.y * b.y * 1.6 + t * 1.7, 23.0) * 0.8 - 1.0;
                float reach = Hills(cell.x * b.x, t * 0.55, 25.0) * 0.65 + Hills(cell.x * b.x * 2.3 + 5.0, cell.y * b.y * 0.5 + t * 1.3, 27.0) * 0.7 - 0.62;
                float2 by = floor(float2(lean * a.y * high, reach * a.z * smoothstep(0.0, 0.35, high)) * weight + 0.5) * size;
                by.y = min(by.y, max(0.0, floor((c.y - middle.y) / size) * size));
                // A painted pixel that comes from elsewhere has one colour, the one in its middle: so no thin slivers of its neighbours show.
                float2 source = floor(middle + by + 0.5);
                float3 colour = Picture(at);
                if (dot(by, by) > 0.5 && ZoneOf(MaskAt(source)) == zone)
                {
                    // The wall never shows inside the fire: where it burns in the painting, only what burns can come.
                    float3 taken = Picture(source);
                    if (Burns(taken) || !Burns(Picture(middle))) colour = taken;
                }
                float heat = Hills(cell.x * 0.25, cell.y * 0.3 + t * 1.2, 29.0) - 0.45;
                return colour * (1.0 + b.z * heat * weight);
            }

            float3 Flow(float2 at, float zone, float weight, float4 a, float4 b, float4 c, float4 d)
            {
                // The painted water stays; light runs down it in short threads, each thread at its own pace.
                float2 along = a.yz / max(length(a.yz), 0.01);
                float side = at.x * along.y - at.y * along.x, thread = floor(side * b.x * 3.0), pace = 0.8 + 0.4 * Chance(thread, 3.0, 31.0);
                float down = (dot(at, along) - _Size.w * a.w * pace) * b.y + 40.0 * Chance(thread, 7.0, 32.0);
                float streak = smoothstep(0.5, 0.85, Hills(down, thread, 33.0) * 0.7 + Hills(down * 2.3, thread, 35.0) * 0.3);
                float3 colour = Picture(at);
                return colour * (1.0 + weight * b.z * (1.7 * streak - 0.45)) + d.xyz * (weight * b.z * streak);
            }

            // Things with a light of their own (crystals, glowing moss, coals): the light wanders through them.
            float3 Shine(float2 at, float weight, float4 a, float4 b, float4 c)
            {
                float3 colour = Picture(at);
                float wave = Hills(at.x * b.x - _Size.w * a.y, at.y * b.y - _Size.w * a.z, 37.0) * 0.7 + 0.3 * Hills(at.x * b.x * 3.0, at.y * b.y * 3.0 - _Size.w * a.w, 39.0);
                return colour * (1.0 + weight * b.z * smoothstep(c.x, c.y, Bright(colour)) * (wave * 2.4 - 1.0));
            }

            // Where the sheet of clouds takes its colour from: the pixel to the left, how far it is to the next one, and how much of the sheet is there.
            float3 Sheet(float2 at, float x, float zone, float weight, float4 a)
            {
                float from = abs(x - a.y * sin(6.2832 * _Size.w / a.z)), last = _Size.x - 1.0;
                from = last - abs(last - from);
                float left = floor(from), part = saturate((from - left - 0.5) * 2.0 + 0.5);
                float3 one = MaskAt(float2(left, at.y)), two = MaskAt(float2(left + 1.0, at.y));
                float there = min(ZoneOf(one) == zone ? one.y : 0.0, ZoneOf(two) == zone ? two.y : 0.0);
                return float3(left, part, smoothstep(0.0, 1.0, min(weight, there)));
            }

            // Clouds: the painted sky glides as one stiff sheet, so nothing in it bends. At its borders it fades into the sky that stands
            // still. Light passes over it, and what glows behind the clouds comes and goes.
            float3 Clouds(float2 at, float2 fine, float zone, float weight, float4 a, float4 b, float4 c)
            {
                float3 sheet = Sheet(at, fine.x, zone, weight, a);
                float3 colour = lerp(Picture(at), lerp(Picture(float2(sheet.x, at.y)), Picture(float2(sheet.x + 1.0, at.y)), sheet.y), sheet.z);
                float shade = Hills((at.x - _Size.w * a.w) * b.x, at.y * b.y, 71.0) - 0.5;
                float glow = smoothstep(c.x, c.y, Bright(colour)) * (Hills(at.x * 0.012 + 3.0, _Size.w * 0.33, 73.0) * 0.6 + Hills(at.x * 0.03, at.y * 0.03 + _Size.w * 0.7, 75.0) * 0.4 - 0.45);
                return colour * (1.0 + weight * (b.z * 2.0 * shade + b.w * 2.0 * glow));
            }

            // A sea with painted waves: they stand as they are, only light goes over them. It comes towards the eye like a swell, and foam and glints twinkle.
            float3 Swell(float2 at, float weight, float4 a, float4 b, float4 c, float4 d)
            {
                float steep = 0.78 / max(c.y - c.x, 1.0), near = clamp(0.22 + steep * (at.y - c.x), 0.22, 1.3);
                float u = (at.x - _Size.x * 0.5) / near, v = log(near) / steep, t = _Size.w * a.w;
                float3 colour = Picture(at);
                float swell = Hills(u / b.x - t * 0.13, v / b.y - t, 91.0) * 0.7 + Hills(u / b.x * 2.6 + t * 0.2, v / b.y * 2.2 - t * 1.7, 93.0) * 0.3 - 0.5, light = Bright(colour);
                float glint = Hills(floor(at.x / 3.0) * 0.9 - _Size.w * c.z, floor(at.y / 2.0) * 1.7 + _Size.w * 1.6, 9.0) * 2.0 - 0.95;
                float foam = Hills(at.x * 0.16 - _Size.w * 0.5, at.y * 0.2 - _Size.w * 0.9, 95.0) - 0.5;
                // Painted crests are lines brighter than what lies over and under them. Foam and light run along them; the lines stay where they are.
                float crest = smoothstep(0.006, 0.06, light - 0.5 * (Bright(Picture(at + float2(0.0, 3.0 + 3.0 * near))) + Bright(Picture(at - float2(0.0, 3.0 + 3.0 * near)))));
                float run = smoothstep(0.5, 0.78, Hills(u * a.y - _Size.w * a.z, v * a.y * 3.0, 103.0));
                colour = colour * max(0.5, 1.0 + weight * (2.0 * b.z * swell + d.w * smoothstep(0.08, 0.35, light) * glint + b.w * 2.0 * smoothstep(0.12, 0.4, light) * foam + crest * (1.5 * run - 0.45)));
                return colour + d.xyz * (weight * (b.z * max(0.0, swell) * smoothstep(0.02, 0.12, light) + 1.1 * crest * run * near * saturate(0.8 - 2.0 * light)));
            }

            // Bubbles in a bottle: each climbs in its own time, a painted pixel at a time, and bursts at the surface.
            float3 Bubbles(float2 at, float zone, float weight, float4 a, float4 b, float4 c, float4 d)
            {
                float2 cell = floor((at - b.yz) / b.x);
                float3 here = MaskAt(floor((cell + 0.5) * b.x + b.yz)); // a painted pixel is in the bottle or it is not
                float inside = ZoneOf(here) == zone ? 1.0 : 0.0;
                float top = floor((c.x - b.z) / b.x), deep = floor((c.y - b.z) / b.x) - top, column = floor(cell.x / a.z), bright = 0.0;
                for (int k = 0; k < 2; k++)
                {
                    float own = column * 2.0 + (float)k, pace = a.y * (0.75 + 0.5 * Chance(own, 1.0, 81.0)), life = deep / pace + 0.45, wait = 0.3 + 2.2 * Chance(own, 2.0, 82.0) / a.w;
                    float turns = _Size.w / (life + wait) + Chance(own, 3.0, 83.0), turn = floor(turns), age = (turns - turn) * (life + wait);
                    if (age > life) continue;
                    float x = column * a.z + floor(Chance(own, turn, 84.0) * a.z) + floor(sin(age * 3.0 + own) * 0.8 + 0.5), up = age * pace;
                    float big = step(0.72, Chance(own, turn, 85.0)), across = cell.x - x, high = top + deep - floor(up) - cell.y;
                    if (up < deep)
                    {
                        if (across > -0.5 && across < 0.5 + big && high > -0.5 && high < 0.5 + big) bright = max(bright, (big > 0.5 && (across > 0.5 || high < 0.5) ? 0.4 : 1.0) * saturate(up));
                    }
                    else
                    {
                        // It bursts: a flat ring on the surface, then two drops beside it.
                        float gone = (age - deep / pace) / 0.45;
                        if (gone < 0.4 && abs(across) < 1.5 && abs(cell.y - top) < 0.5) bright = max(bright, across == 0.0 ? 0.35 : 0.7);
                        if (gone >= 0.4 && abs(abs(across) - 1.0) < 0.5 && abs(cell.y - top + 1.0) < 0.5) bright = max(bright, 0.7 - 0.6 * gone);
                    }
                }
                float3 colour = Picture(at);
                float wave = Hills(at.x * 0.03, at.y * 0.04 + _Size.w * 0.35, 86.0) - 0.45;
                colour = colour * (1.0 + weight * b.w * smoothstep(0.1, 0.4, Bright(colour)) * wave * 2.0);
                return lerp(colour, d.xyz, bright * inside * c.z);
            }

            // What turns inside a ball of glass, in whole painted pixels. It never takes what is painted on the glass, and light runs into its middle.
            float3 Spin(float2 at, float zone, float weight, float4 a, float4 b, float4 c)
            {
                float2 away = (floor((at - c.zw) / b.x) + 0.5) * b.x + c.zw - c.xy;
                float round = length(away), turned = 6.2832 * floor(_Size.w * 12.0) / (12.0 * a.y);
                float3 colour = Picture(at), sum = float3(0.0, 0.0, 0.0);
                float taken = 0.0;
                if (round > b.x * 1.2)
                {
                    // Nine places of the painted pixel together: so the arms stay whole while they turn.
                    for (int j = 0; j < 9; j++)
                    {
                        float2 spot = away + float2((float)(j % 3) - 1.0, (float)(j / 3) - 1.0) * (b.x * 0.33);
                        for (int k = 0; k < 3; k++)
                        {
                            float angle = turned + (float)k * 0.7;
                            float2 source = floor(c.xy + float2(cos(angle) * spot.x + sin(angle) * spot.y, cos(angle) * spot.y - sin(angle) * spot.x));
                            if (ZoneOf(MaskAt(source)) != zone) continue;
                            sum += Picture(source);
                            taken += 1.0;
                            break;
                        }
                    }
                    if (taken > 0.5) colour = lerp(colour, sum / taken * lerp(0.75, 1.25, saturate(Bright(sum / taken) * 2.6 - 0.3)), smoothstep(0.0, 1.0, weight));
                }
                float wave = sin(6.2832 * (round / a.z + _Size.w * a.w));
                return colour * (1.0 + b.z * wave * saturate(round / a.z) + b.w * (1.0 - smoothstep(0.0, a.z, round)) * (0.5 + 0.5 * sin(_Size.w * 1.9)));
            }

            // Crystals: their light wanders as in Shine, and now and then a gleam runs over them.
            float3 Gleam(float2 at, float weight, float4 a, float4 b, float4 c)
            {
                float3 colour = Shine(at, weight, float4(0.0, 0.12, 0.1, 0.8), b, c);
                float2 cell = floor(at / _Size.z) * _Size.z;
                float turns = _Size.w / a.y, way = (turns - floor(turns)) * a.y * a.z - 60.0;
                float beyond = cell.x * 0.8 + cell.y * 0.6 - c.z - way, gleam = smoothstep(a.w, 0.0, abs(beyond)) + 0.6 * smoothstep(a.w * 0.5, 0.0, abs(beyond + a.w * 2.2));
                return colour * (1.0 + weight * b.w * gleam) + float3(0.16, 0.17, 0.2) * (weight * b.w * gleam * smoothstep(0.03, 0.3, Bright(colour)));
            }

#if OPEN_SKY
            // How much of the open sky is seen here now: clouds that drift take their place in it along.
            float Seen(float2 fine)
            {
                float2 at = floor(fine + 0.5);
                float3 mask = MaskAt(at);
                float4 a = _ZoneA[(int)ZoneOf(mask)];
                float open = OpenAt(at);
                if (abs(a.x - 8.0) < 0.5)
                {
                    float3 sheet = Sheet(at, fine.x, ZoneOf(mask), mask.y, a);
                    open = lerp(open, lerp(OpenAt(float2(sheet.x, at.y)), OpenAt(float2(sheet.x + 1.0, at.y)), sheet.y), sheet.z);
                }
                return open;
            }

            // Rain far away. It hangs on its cloud: it begins behind the cloud's lower edge, drifts with it, and is lost in the haze over the horizon.
            float3 Rain(float2 fine, float3 colour)
            {
                float down = fine.y - _RainA.z, deep = _RainA.w - _RainA.z;
                if (down < 0.0 || down > deep) return colour;
                float4 cloud = _ZoneA[(int)_RainB.w];
                float side = fine.x - cloud.y * sin(6.2832 * _Size.w / cloud.z) + _RainB.x * down; // where this thread leaves the cloud
                float thick = smoothstep(_RainA.x, _RainA.x + 30.0, side) * smoothstep(_RainA.y, _RainA.y - 30.0, side);
                if (thick < 0.01) return colour;
                // It falls in loose curtains, here thicker and there thinner.
                thick = thick * (1.0 - smoothstep(0.55, 1.0, down / deep)) * (0.3 + 0.9 * smoothstep(0.25, 0.75, Hills(side * 0.03 - _Size.w * 0.05, _Size.w * 0.06, 111.0)));
                float sum = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    float wide = 3.1 + 1.7 * (float)k, thread = floor(side / wide), own = Chance(thread, (float)k, 113.0);
                    float thin = saturate(1.25 - 1.6 * abs(side - (thread + 0.2 + 0.6 * own) * wide));
                    float fall = (fine.y - _Size.w * _RainB.y * (0.8 + 0.4 * own)) / (26.0 + 16.0 * (float)k) + 37.0 * Chance(thread, (float)k, 115.0), drop = floor(fall), way = fall - drop;
                    float stretch = 0.35 + 0.5 * Chance(thread, drop, 117.0 + (float)k);
                    sum += thin * smoothstep(0.0, stretch, way) * smoothstep(stretch + 0.08, stretch, way) * (0.35 + 0.65 * Chance(thread, drop, 121.0 + (float)k));
                }
                thick = thick * _RainB.z * min(sum, 1.2);
                return thick < 0.004 ? colour : lerp(colour, _RainC.xyz, thick * Seen(fine));
            }

            // A shooting star: a white head, and a tail that gets thinner and fades. A comet is larger, its tail takes on the colour, and it glows.
            float3 Star(float2 at, float4 a, float4 b)
            {
                float2 far = at - a.xy;
                float back = -dot(far, a.zw), across = abs(far.x * a.w - far.y * a.z), round = length(far), tail = step(0.0, back);
                float left = saturate(1.0 - max(back, 0.0) / max(b.x, 1.0));
                float3 white = float3(1.0, 0.94, 0.97), tint = lerp(white, _StarColour.xyz, b.w);
                // Painted, not drawn with a ruler: the head is a little uneven, the tail gets thin quickly and breaks into bright dots toward its end.
                float part1 = floor(back * 0.8), uneven = Chance(part1, 5.0, 131.0), dots = lerp(0.25 + 1.1 * step(0.5, frac(back * 0.4)), 0.8 + 0.4 * uneven, smoothstep(0.3, 0.62, left));
                float head = saturate(1.8 - round / b.z - 0.5 * b.w * Chance(floor(far.x * 2.0), floor(far.y * 2.0), 133.0));
                float trail = tail * pow(left, 1.7 - 0.9 * b.w) * lerp(1.0, dots, b.w) * saturate(1.4 - across / (b.z * (0.2 + 0.62 * left * left * lerp(1.0, 0.6 + 0.6 * uneven, b.w))));
                float near = saturate(1.0 - round / (7.0 * b.z)), beside = saturate(1.0 - across / (3.2 * b.z));
                float glow = (0.1 + 0.32 * b.w) * near * near * near + 0.22 * b.w * tail * left * beside * beside * beside;
                return (max(head * white, trail * lerp(tint, white, smoothstep(0.2, 0.85, left))) + tint * glow) * b.y;
            }

            // Its mirror image in still water: the ripples break it into short flat dashes, and under the head a column of them glitters.
            float3 Streak(float2 at, float2 fine, float high, float4 a, float4 b)
            {
                float back = (a.y - high) / max(a.w, 0.1), left = saturate(1.0 - back / max(b.x, 1.0)), row = floor(fine.y * 2.0 + 0.5), t = _Size.w;
                float there = smoothstep(0.36, 0.6, Hills(row * 0.73, t * 2.2, 123.0)), off = 3.5 * (Hills(row * 0.9, t * 1.3, 125.0) - 0.5);
                float wide = b.z * (0.2 + 3.6 * Hills(row * 1.31, t * 1.7, 127.0)) * (0.3 + 0.7 * left);
                float dash = back > -1.0 && left > 0.0 ? there * left * saturate(wide - abs(fine.x - a.x + back * a.z - off)) : 0.0;
                float from = abs(high - a.y), column = saturate(1.0 - from / (15.0 * b.z)) * smoothstep(0.45, 0.65, Hills(row * 0.61 + 9.0, t * 2.6, 129.0)) * saturate(1.1 * b.z - abs(fine.x - a.x - 0.4 * off));
                float near = saturate(1.0 - length(float2(fine.x - a.x, high - a.y)) / (8.0 * b.z));
                float3 white = float3(1.0, 0.94, 0.97), tint = lerp(white, _StarColour.xyz, b.w);
                return (max(dash, 0.8 * b.w * column) * lerp(tint, white, smoothstep(0.25, 0.95, left)) + tint * (0.16 * b.w * near * near)) * b.y;
            }

            // They fly behind everything but the sky, and what hides them hides their mirror image as well.
            float3 Stars(float2 at, float2 fine, float3 colour, float3 mask)
            {
                float2 spot = fine;
                float3 light;
                if (fine.y > _Stars.y)
                {
                    spot.y = 2.0 * _Stars.y - fine.y;
                    light = Streak(at, fine, spot.y, _StarA[0], _StarB[0]);
                    if (_Stars.x > 1.5) light = max(light, Streak(at, fine, spot.y, _StarA[1], _StarB[1]));
                    light = light * (abs(_ZoneA[(int)ZoneOf(mask)].x - 2.0) > 0.5 ? 0.0 : _Stars.z * mask.y);
                }
                else
                {
                    light = Star(fine, _StarA[0], _StarB[0]);
                    if (_Stars.x > 1.5) light = max(light, Star(fine, _StarA[1], _StarB[1]));
                }
                if (Bright(light) > 0.003) colour = colour + light * Seen(spot);
                return colour;
            }
#endif

            float3 Moved(float2 at, float2 fine, float3 mask)
            {
                float zone = ZoneOf(mask), weight = mask.y;
                int i = (int)zone;
                float4 a = _ZoneA[i], b = _ZoneB[i], c = _ZoneC[i], d = _ZoneD[i];
                float3 colour;
                if (zone < 0.5 || a.x < 0.5) colour = Picture(at);
                else if (a.x < 1.5) colour = Sway(at, zone, weight, a, b, c);
                else if (a.x < 2.5) colour = Water(at, zone, weight, a, b, c, d);
                else if (a.x < 3.5) colour = Drift(at, zone, weight, a, b);
                else if (a.x < 4.5) colour = Flame(at, zone, weight, a, b, c);
                else if (a.x < 5.5) colour = Flow(at, zone, weight, a, b, c, d);
                else if (a.x < 6.5) colour = Shine(at, weight, a, b, c);
                else if (a.x < 7.5) colour = Bend(at, zone, weight, mask.z, a, b);
                else if (a.x < 8.5) colour = Clouds(at, fine, zone, weight, a, b, c);
                else if (a.x < 9.5) colour = Bubbles(at, zone, weight, a, b, c, d);
                else if (a.x < 10.5) colour = Spin(at, zone, weight, a, b, c);
                else if (a.x < 11.5) colour = Gleam(at, weight, a, b, c);
                else colour = Swell(at, weight, a, b, c, d);
                return colour;
            }

            // What belongs to piece i at a place of the picture: four pixels, each only if it is part of it; between them a short soft step.
            float4 PieceAt(float2 from, int i)
            {
                float2 corner = floor(from), part = saturate((from - corner - 0.5) * 2.0 + 0.5);
                float4 sum = float4(0.0, 0.0, 0.0, 0.0);
                for (int k = 0; k < 4; k++)
                {
                    float2 next = float2(k == 1 || k == 3 ? 1.0 : 0.0, k > 1 ? 1.0 : 0.0), spot = corner + next;
                    float share = (next.x > 0.5 ? part.x : 1.0 - part.x) * (next.y > 0.5 ? part.y : 1.0 - part.y);
                    if (abs(BehindAt(spot).w * 31.875 - (float)(i + 1)) < 0.3) sum += float4(Picture(spot), 1.0) * share;
                }
                return sum;
            }

            // A ship on the horizon. It rolls around a point in the water line and never leaves the water: under the line only water is drawn, and the
            // hull goes on below, so it dips in. In the water stands its mirror image, which rolls the other way and is broken up by the waves.
            float3 Ship(float2 at, float3 colour, int i, float4 a, float4 b, float4 c)
            {
                float deep = at.y - b.z, t = _Size.w;
                float2 spot = at;
                if (deep > 0.0)
                {
                    float row = floor(deep), loose = min(1.0, deep * 0.12);
                    spot = float2(at.x + 3.2 * loose * (Hills(row * 0.9 - t * 1.1, t * 0.8, 97.0) - 0.5), b.z - deep * 1.5);
                }
                float2 far = spot - a.xy - c.zw;
                if (dot(far, far) > b.y * b.y) return colour;
                float2 from = a.xy + float2(c.y * far.x + c.x * far.y, c.y * far.y - c.x * far.x);
                from.y = min(from.y, b.w);
                float4 ship = PieceAt(from, i);
                if (deep <= 0.0) return colour * (1.0 - ship.w) + ship.xyz;
                float broken = smoothstep(0.25, 0.6, Hills(at.x * 0.35 + floor(deep) * 5.3, t * 1.5 - deep * 0.4, 99.0) + 0.45 * saturate(1.0 - deep * 0.18));
                float amount = ship.w * broken * 0.85 * saturate(1.15 - deep * 1.5 / b.y);
                colour = lerp(colour, ship.xyz * 0.6 + colour * ship.w * 0.12, amount);
                // A little foam at both ends of the hull; under its middle it would look like a gap.
                float4 hull = PieceAt(float2(a.x + (at.x - a.x) * 0.92, b.w), i);
                float foam = hull.w * smoothstep(4.0, 9.0, abs(at.x - a.x)) * saturate(1.3 - deep) * smoothstep(0.5, 0.75, Hills(at.x * 0.55 - t * 0.9, t * 1.3, 101.0));
                return colour + float3(0.36, 0.3, 0.2) * foam;
            }

            // Things cut out of the picture: a lantern turns around its hook, a plant bends from its root. Each moves as one, so it keeps its shape.
            float4 Pieces(float2 at, float3 colour, float solid, float4 band)
            {
                float3 bare = colour; // where nothing is, its colour still shows at the soft edge of the house
                colour = colour * solid;
                int count = (int)min(_LightCount.y, band.y);
                for (int i = (int)band.x; i < count; i++)
                {
                    float4 a = _PieceA[i], b = _PieceB[i], c = _PieceC[i];
                    if (b.x > 2.5) { colour = Ship(at, colour, i, a, b, c); continue; }
                    float2 far = at - a.xy - c.zw, from;
                    if (b.x < 1.5)
                    {
                        if (dot(far, far) > b.y * b.y) continue;
                        from = a.xy + float2(c.y * far.x + c.x * far.y, c.y * far.y - c.x * far.x);
                    }
                    else
                    {
                        // "along" runs from the root to the tip, and the push goes across it: so the inverse is exact and nothing gets longer.
                        float along = dot(far, a.zw), across = far.y * a.z - far.x * a.w;
                        if (along < -4.0 || along > b.y || abs(across) > b.z) continue;
                        if (_Size.z > 1.5 && abs(a.z * a.w) < 0.01) along = dot((floor((a.xy + far) / _Size.z) + 0.5) * _Size.z - a.xy, a.zw); // big painted pixels stay square
                        float push = c.x * pow(saturate(along / b.y), b.w);
                        from = a.xy + far - float2(-a.w, a.z) * push;
                    }
                    // Four pixels, each only if it belongs to this piece; between them a short soft step, so it glides and stays crisp.
                    float2 corner = floor(from), part = saturate((from - corner - 0.5) * 2.0 + 0.5);
                    float3 sum = float3(0.0, 0.0, 0.0);
                    float covered = 0.0, thick = 0.0;
                    for (int k = 0; k < 4; k++)
                    {
                        float2 next = float2(k == 1 || k == 3 ? 1.0 : 0.0, k > 1 ? 1.0 : 0.0), spot = corner + next;
                        float share = (next.x > 0.5 ? part.x : 1.0 - part.x) * (next.y > 0.5 ? part.y : 1.0 - part.y);
                        if (share < 0.002 || abs(BehindAt(spot).w * 31.875 - (float)(i + 1)) > 0.3) continue;
                        float3 inside = MaskAt(spot); // a fire burns on in a basket that swings
                        sum += (inside.x > 0.0 && _ZoneB[(int)ZoneOf(inside)].w > 0.75 ? Moved(spot, spot, inside) : Picture(spot)) * (share * Solid(spot));
                        thick += share * Solid(spot);
                        covered += share;
                    }
                    colour = colour * (1.0 - covered) + sum;
                    solid = solid * (1.0 - covered) + thick;
                }
                return float4(solid > 0.004 ? colour / max(solid, 0.004) : bare, solid);
            }

            // Mist that passes, or light that falls through water.
            float3 Veiled(float2 at, float blue, float3 colour)
            {
                int i = blue > 0.501 ? 1 : 0; // the upper half of the mask's blue is the second veil
                float weight = saturate(blue * 2.008 - (float)i * 1.008);
                float4 a = _VeilA[i], b = _VeilB[i];
                if (a.x < 0.5 || weight < 0.01) return colour;
                float2 cell = floor(at / b.w) * b.w;
                float t = _Size.w * a.y;
                if (a.x < 1.5)
                {
                    float x = cell.x * a.z - t * a.z, y = cell.y * a.z * 2.4;
                    float bank = Hills(x, y + _Size.w * 0.02, 41.0) * 0.5 + Hills(x * 2.1 - t * a.z * 0.6, y * 2.1, 43.0) * 0.3 + Hills(x * 4.3 - t * a.z, y * 4.3 - _Size.w * 0.05, 45.0) * 0.2;
                    float thick = smoothstep(b.x, b.y, bank) * a.w * weight;
                    return lerp(colour, _VeilC[i].xyz, floor(thick * 24.0 + Chance(cell.x, cell.y, 47.0)) / 24.0);
                }
                float ray = (cell.x + cell.y * b.x) * a.z;
                float shaft = Hills(ray + t * 0.13, _Size.w * 0.12, 51.0) * Hills(ray * 2.7 - t * 0.21, _Size.w * 0.17, 53.0);
                float shine = smoothstep(0.18, 0.62, shaft) * a.w * weight;
                return colour * (1.0 + 1.6 * shine) + _VeilC[i].xyz * (0.35 * shine);
            }

            // Fires and lamps: their light comes and goes on everything around them.
            float3 Lit(float2 at, float3 colour, float4 band)
            {
                int count = (int)min(_LightCount.x, band.y);
                for (int i = (int)band.x; i < count; i++)
                {
                    float4 light = _LightA[i];
                    float2 away = at - light.xy;
                    float square = dot(away, away);
                    if (square >= light.z * light.z * 0.81) continue; // farther out it is less than one step of colour
                    float far = 1.0 - sqrt(square) / light.z;
                    float play = 0.7 + 0.6 * Hills(at.x * 5.0 / light.z + (float)i * 9.0, at.y * 5.0 / light.z + _Size.w * 1.3, 55.0);
                    float amount = light.w * far * far * (3.0 - 2.0 * far) * play;
                    // Brighter in the colour of the fire; darker it keeps its red longest, or a yellow flame would look green.
                    float3 tint = amount > 0.0 ? lerp(float3(1.0, 1.0, 1.0), _LightB[i].xyz, 0.55) : float3(0.7, 0.85, 0.9);
                    // What is as bright as it can be stays as it is: more light would push a yellow flame into green.
                    float room = amount > 0.0 ? saturate(1.1 - max(colour.x, max(colour.y, colour.z))) : 1.0;
                    colour = colour * (1.0 + amount * room * tint) + _LightB[i].xyz * (max(0.0, amount) * room * _LightB[i].w);
                }
                return colour;
            }

            // The light a lantern was painted with on the wall swings along: it is taken away where it was and put where the lantern hangs now.
            // Only the light moves, never the wall.
            float3 Glows(float2 at, float3 colour, float4 band)
            {
                int count = (int)min(_LightCount.w, band.w);
                for (int i = (int)band.z; i < count; i++)
                {
                    float4 a = _GlowA[i];
                    float2 painted = at - a.xy;
                    float was = dot(painted, painted);
                    if (was >= (a.z + 10.0) * (a.z + 10.0)) continue; // it swings less far than that
                    float4 b = _GlowB[i];
                    float now = length(at - _GlowC[i].xy);
                    was = sqrt(was);
                    was = pow(saturate(1.0 - max(was, a.w) / a.z), b.w);
                    now = pow(saturate(1.0 - max(now, a.w) / a.z), b.w);
                    colour = colour * clamp((1.0 + b.xyz * now) / (1.0 + b.xyz * was), 0.3, 3.0);
                }
                return colour;
            }

            // "at" is a pixel of the picture, "fine" the same place between them when more is drawn than was painted.
            float4 Living(float2 at, float2 fine)
            {
                int row = (int)clamp(at.y * 16.0 / _Size.y, 0.0, 15.0);
                float4 near = _BandA[row];
                float3 mask = MaskAt(at);
                float3 colour = Moved(at, fine, mask);
                float solid = Solid(at);
                bool mist = _LightCount.y > 0.5 && _VeilA[mask.z > 0.501 ? 1 : 0].x < 1.5;
                if (_LightCount.y > 0.5)
                {
                    float4 behind = BehindAt(at);
                    if (behind.w > 0.02) colour = behind.xyz;
                    if (behind.w > 0.02 && _LightCount.z > 0.5) solid = 1.0 - mask.z; // behind a lantern outside of the wall there is nothing
                }
#if OPEN_SKY
                if (_RainB.z > 0.0) colour = Rain(fine, colour);
                if (_Stars.x > 0.5) colour = Stars(at, fine, colour, mask);
#endif
                if (_LightCount.y > 0.5)
                {
                    if (mist) colour = Veiled(at, mask.z, colour); // the things that move are near, the mist passes behind them
                    colour = Glows(fine, colour, near);
                    float4 now = Pieces(fine, colour, solid, _BandB[row]);
                    colour = now.xyz;
                    solid = now.w;
                }
                if (!mist) colour = Veiled(at, mask.z, colour);
                return float4(saturate(Lit(at, colour, near)), solid);
            }
            // core end

            float4 Frag(Input input) : SV_Target
            {
                float2 fine = float2(input.uv.x, 1.0 - input.uv.y) * _Size.xy;
                return Living(floor(fine), fine - 0.5);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
