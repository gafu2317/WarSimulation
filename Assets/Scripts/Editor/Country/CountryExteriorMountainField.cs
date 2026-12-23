using UnityEngine;

namespace WarSimulation.CountryComparison.Editor
{
    public struct TerrainSample
    {
        public float height;
        public float roadMask;
        public float bankMask;
        public float forestMask;
        public float ridgeAo;
    }

    public static class CountryExteriorMountainField
    {
        public static readonly Vector2 TownCenter = new(154f, 0f);
        public static readonly Vector2 BasinCenter = new(154f, 28f);
        public static readonly Vector2 SouthGate = new(154f, -112f);
        public static readonly Vector2 EastGate = new(266f, -34f);

        public const float BaseGroundY = -0.004f;
        public const float RiverHalfWidth = 3.7f;

        public static readonly Vector2[] WallOutlineLocal =
        {
            new(-92f, -112f),
            new(92f, -112f),
            new(112f, -92f),
            new(112f, 148f),
            new(92f, 168f),
            new(-92f, 168f),
            new(-112f, 148f),
            new(-112f, -92f)
        };

        private static readonly Vector2[] WestRiver =
        {
            new(-900f, -18f),
            new(-416f, 18f),
            new(-306f, 8f),
            new(-266f, 8f),
            new(-42f, 8f),
            new(42f, 8f)
        };

        private static readonly Vector2[] EastRiver =
        {
            new(266f, 8f),
            new(306f, 8f),
            new(416f, -4f),
            new(900f, 30f)
        };

        // Extended valley guides curve gently past the visible river ends behind mountain shoulders.
        private static readonly Vector2[] WestValleyGuide =
        {
            new(-1420f, -155f),
            new(-1140f, -68f),
            new(-900f, -18f),
            new(-416f, 18f),
            new(-306f, 8f),
            new(-266f, 8f),
            new(-42f, 8f),
            new(42f, 8f)
        };

        private static readonly Vector2[] EastValleyGuide =
        {
            new(266f, 8f),
            new(306f, 8f),
            new(416f, -4f),
            new(900f, 30f),
            new(1140f, 125f),
            new(1420f, 260f)
        };

        private static readonly Vector2[] SouthRoad =
        {
            new(154f, -112f),
            new(150f, -155f),
            new(140f, -225f),
            new(130f, -340f),
            new(148f, -480f),
            new(165f, -620f),
            new(138f, -830f),
            new(110f, -1050f)
        };

        private static readonly Vector2[] EastRoad =
        {
            new(266f, -34f),
            new(302f, -35f),
            new(340f, -38f),
            new(395f, -48f),
            new(450f, -58f),
            new(530f, -49f),
            new(610f, -40f),
            new(765f, -52f),
            new(920f, -65f)
        };

        private struct Massif
        {
            public Vector2 center;
            public Vector2 radii;
            public float angle;
            public float height;
            public float sharpness;

            public Massif(float x, float z, float rx, float rz, float angleDeg, float height, float sharpness = 1.45f)
            {
                center = new Vector2(x, z);
                radii = new Vector2(rx, rz);
                angle = angleDeg * Mathf.Deg2Rad;
                this.height = height;
                this.sharpness = sharpness;
            }
        }

        // Composed asymmetric basin massifs around the walled town (world XZ).
        private static readonly Massif[] Massifs =
        {
            // North-West massif behind/left of castle (pulled slightly closer for richer initial/overview framing).
            new(-130f, 385f, 325f, 220f, -20f, 162f, 1.48f),
            new(-340f, 600f, 395f, 255f, 14f, 215f, 1.40f),
            new(55f, 455f, 245f, 175f, 10f, 134f, 1.55f),

            // North-East massif slightly recessed with a shallow scenic saddle behind castle.
            new(405f, 460f, 345f, 220f, 22f, 158f, 1.48f),
            new(250f, 705f, 365f, 235f, -8f, 206f, 1.38f),
            new(655f, 650f, 405f, 260f, -18f, 225f, 1.38f),
            new(90f, 895f, 480f, 290f, 4f, 242f, 1.32f),

            // West flanking shoulders around the west river valley.
            new(-190f, 215f, 195f, 150f, -12f, 96f, 1.50f),
            new(-485f, 255f, 280f, 195f, 8f, 148f, 1.42f),
            new(-235f, -185f, 215f, 170f, 20f, 90f, 1.50f),
            new(-565f, -180f, 290f, 205f, -10f, 140f, 1.42f),
            // Placed gently offset from the west river centerline so the far river end bends behind an overlapping shoulder.
            new(-1060f, 195f, 290f, 270f, 12f, 175f, 1.35f),
            new(-1060f, -245f, 290f, 270f, -10f, 168f, 1.35f),

            // East flanking shoulders around the east river valley.
            new(490f, 225f, 215f, 160f, 15f, 106f, 1.50f),
            new(740f, 275f, 300f, 205f, -14f, 156f, 1.42f),
            new(485f, -255f, 220f, 170f, -18f, 88f, 1.50f),
            new(810f, -240f, 300f, 215f, 12f, 144f, 1.42f),
            new(1210f, 220f, 300f, 280f, -12f, 182f, 1.35f),
            new(1210f, -165f, 300f, 280f, 10f, 176f, 1.35f),

            // South-West & South-East moderate framing hills.
            new(-155f, -420f, 270f, 215f, 30f, 108f, 1.48f),
            new(-480f, -550f, 350f, 255f, -12f, 162f, 1.38f),
            new(485f, -460f, 280f, 215f, -28f, 114f, 1.48f),
            new(810f, -585f, 360f, 265f, 15f, 166f, 1.38f),

            // Outer far-horizon peaks behind the south valley sides.
            new(-280f, -890f, 430f, 300f, 8f, 198f, 1.35f),
            new(600f, -900f, 440f, 300f, -10f, 202f, 1.35f)
        };

        // Knolls with a rock face toward the camera (south) and a grassy back: centre, radii, height.
        private static readonly (Vector2 center, Vector2 radii, float height)[] Knolls =
        {
            (new(60f, 226f), new(46f, 27f), 15f),
            (new(254f, 222f), new(48f, 27f), 16f),
            (new(156f, 268f), new(44f, 22f), 13f),
            (new(-14f, 190f), new(34f, 28f), 12f),
            (new(330f, 176f), new(38f, 32f), 14f),
            (new(-14f, 88f), new(34f, 30f), 11f),
            (new(-28f, -62f), new(42f, 30f), 12f),
            (new(326f, 82f), new(36f, 28f), 12f),
            (new(346f, -104f), new(42f, 30f), 12f),
            (new(78f, -178f), new(44f, 24f), 10f),
            (new(238f, -182f), new(46f, 24f), 11f),
            (new(-6f, -172f), new(38f, 28f), 13f),
            (new(330f, -190f), new(40f, 28f), 13f)
        };

        private static float KnollHeight(Vector2 p)
        {
            Vector2 warped = p + new Vector2(Fbm(p * 0.045f) - 0.47f, Fbm(p * 0.045f + new Vector2(17.3f, 5.9f)) - 0.47f) * 26f;
            float height = 0f;
            foreach (var knoll in Knolls)
            {
                Vector2 d = (warped - knoll.center) / knoll.radii;
                float r = d.magnitude;
                if (r >= 1f) continue;
                float south = r > 0f ? -d.y / r : 0f;
                float slope = Mathf.Lerp(0.85f, 0.24f, Smoothstep(-0.1f, 0.65f, south));
                height = Mathf.Max(height, knoll.height * Smoothstep(1f, 1f - slope, r));
            }
            return height;
        }

        /// <summary>Woods gather into masses with clearings between them, thickest around the knolls and behind the castle.</summary>
        public static float WoodDensity(Vector2 p)
        {
            float wallDist = SignedDistanceOutsideWall(p);
            RiverDistanceAndWaterY(p, out float riverDist, out _);
            float mass = Fbm(p * 0.019f + new Vector2(71.4f, 12.8f)) + Mathf.Clamp01(p.y / 200f) * 0.05f;
            float knoll = 0f;
            foreach (var k in Knolls) knoll = Mathf.Max(knoll, 1f - ((p - k.center) / k.radii).magnitude / 1.7f);
            mass += knoll * 0.16f;
            return Smoothstep(0.45f, 0.52f, mass)
                * Smoothstep(12f, 24f, wallDist)
                * Smoothstep(10f, 24f, riverDist)
                * Smoothstep(9f, 20f, RoadDistance(p));
        }

        public static float SignedDistanceOutsideWall(Vector2 worldXZ)
        {
            Vector2 p = worldXZ - TownCenter;
            bool inside = true;
            float bestSigned = float.NegativeInfinity;
            float minEdgeDist = float.PositiveInfinity;

            for (int i = 0; i < WallOutlineLocal.Length; i++)
            {
                Vector2 a = WallOutlineLocal[i];
                Vector2 b = WallOutlineLocal[(i + 1) % WallOutlineLocal.Length];
                Vector2 ab = b - a;
                float len = ab.magnitude;
                // Polygon is CCW: inward normal is (-ab.y, ab.x) / len.
                // Outward signed distance is dot(p - a, outwardNormal).
                float outward = ((p.x - a.x) * ab.y - (p.y - a.y) * ab.x) / len;
                if (outward > 0f) inside = false;
                if (outward > bestSigned) bestSigned = outward;

                float d = DistanceToSegment(p, a, b);
                if (d < minEdgeDist) minEdgeDist = d;
            }

            return inside ? bestSigned : minEdgeDist;
        }

        public static void RiverDistanceAndWaterY(Vector2 worldXZ, out float distToCenterline, out float waterY)
        {
            float westDist = DistanceToPolyline(worldXZ, WestRiver);
            float eastDist = DistanceToPolyline(worldXZ, EastRiver);
            float townDist = DistanceToSegment(worldXZ, new Vector2(42f, 8f), new Vector2(266f, 8f));
            distToCenterline = Mathf.Min(Mathf.Min(westDist, eastDist), townDist);
            waterY = RiverWaterY(worldXZ.x);
        }

        public static float RiverCenterZ(float worldX)
        {
            Vector2[] line = worldX < 154f ? WestRiver : EastRiver;
            for (int i = 1; i < line.Length; i++)
                if (worldX <= line[i].x)
                    return Mathf.Lerp(line[i - 1].y, line[i].y, Mathf.InverseLerp(line[i - 1].x, line[i].x, worldX));
            return line[^1].y;
        }

        public static float RiverWaterY(float worldX)
        {
            if (worldX >= 42f) return 0.012f;
            return Mathf.Lerp(0.21f, 0.012f, Mathf.InverseLerp(-42f, 42f, worldX));
        }

        public static float RoadDistance(Vector2 worldXZ)
        {
            return Mathf.Min(
                DistanceToPolyline(worldXZ, SouthRoad),
                DistanceToPolyline(worldXZ, EastRoad));
        }

        public static float SampleHeight(Vector2 worldXZ)
        {
            return Sample(worldXZ).height;
        }

        public static Vector3 SampleNormal(Vector2 worldXZ, float step = 2.5f)
        {
            float hL = SampleHeight(new Vector2(worldXZ.x - step, worldXZ.y));
            float hR = SampleHeight(new Vector2(worldXZ.x + step, worldXZ.y));
            float hD = SampleHeight(new Vector2(worldXZ.x, worldXZ.y - step));
            float hU = SampleHeight(new Vector2(worldXZ.x, worldXZ.y + step));
            return new Vector3(hL - hR, 2f * step, hD - hU).normalized;
        }

        public static TerrainSample Sample(Vector2 worldXZ)
        {
            float wallDist = SignedDistanceOutsideWall(worldXZ);
            RiverDistanceAndWaterY(worldXZ, out float riverDist, out float waterY);
            float roadDist = RoadDistance(worldXZ);

            // Subtle domain warp breaks up straight contours and circular rings.
            Vector2 warp = new(
                Fbm(worldXZ * 0.0028f + new Vector2(13.7f, 4.1f)) - 0.5f,
                Fbm(worldXZ * 0.0028f + new Vector2(29.3f, 17.9f)) - 0.5f);
            Vector2 warped = worldXZ + warp * 95f;

            float baseNoise = Fbm(warped * 0.0042f + new Vector2(2.3f, 8.7f));
            float detailNoise = Fbm(warped * 0.0115f + new Vector2(41.2f, 19.6f));
            float ridge = RidgedFbm(warped * 0.0031f + new Vector2(7.4f, 53.1f));
            float fineRidge = RidgedFbm(warped * 0.0072f + new Vector2(61.8f, 12.5f));

            // 1. Flat apron around walls transitions smoothly into gentle rolling foothills.
            float apronFactor = Smoothstep(14f, 95f, wallDist);
            float rolling = (baseNoise * 0.65f + detailNoise * 0.35f) * 28f + 8f;
            float foothillRise = Smoothstep(14f, 145f, wallDist) * (rolling + ridge * 18f);

            // 2. Composed mountain massifs.
            float massifHeight = 0f;
            for (int i = 0; i < Massifs.Length; i++)
            {
                Massif m = Massifs[i];
                Vector2 d = warped - m.center;
                float c = Mathf.Cos(m.angle);
                float s = Mathf.Sin(m.angle);
                float lx = (d.x * c - d.y * s) / m.radii.x;
                float lz = (d.x * s + d.y * c) / m.radii.y;
                float r2 = lx * lx + lz * lz;
                if (r2 >= 1.35f) continue;
                float falloff = Mathf.Clamp01(1f - r2 / 1.35f);
                falloff = falloff * falloff * (3f - 2f * falloff);
                float shaped = Mathf.Pow(falloff, m.sharpness) * m.height;
                float modulation = 0.62f + 0.56f * ridge + 0.22f * fineRidge;
                massifHeight = SmoothMax(massifHeight, shaped * modulation, 28f);
            }

            // 3. Outer continuous mountain rim so no horizon gap ever shows at max zoom-out.
            float basinDist = Vector2.Distance(worldXZ, BasinCenter);
            float outerRimBlend = Smoothstep(460f, 1140f, basinDist);
            float outerRim = outerRimBlend * (128f + 98f * ridge + 46f * baseNoise + 24f * fineRidge);

            float rawHeight = Mathf.Max(foothillRise, SmoothMax(massifHeight, outerRim, 32f));
            float mountainWeight = Smoothstep(45f, 165f, wallDist);
            float terrainH = Mathf.Lerp(foothillRise, rawHeight, mountainWeight);

            // Keep immediate town perimeter strictly flat at BaseGroundY.
            terrainH *= apronFactor;

            // 4. Broad river valley carving using extended valley guides so far river ends curve behind shoulders.
            if (wallDist > 0f)
            {
                float valleyDist = Mathf.Min(
                    DistanceToPolyline(worldXZ, WestValleyGuide),
                    DistanceToPolyline(worldXZ, EastValleyGuide));
                float gorgeTightness = Mathf.Lerp(105f, 175f, Smoothstep(260f, 980f, wallDist));
                float valleyFactor = Smoothstep(22f, gorgeTightness, valleyDist);
                valleyFactor = Mathf.Lerp(0.06f, 1f, valleyFactor);
                terrainH *= Mathf.Lerp(1f, valleyFactor, Smoothstep(0f, 26f, wallDist));
            }

            // 5. Broad road pass grading: roads climb rolling hills in the distance instead of cutting canyon notches.
            if (wallDist > 0f)
            {
                float roadCorridor = Smoothstep(22f, 165f, roadDist);
                float passFloor = Mathf.Lerp(0.10f, 0.42f, Smoothstep(120f, 480f, wallDist));
                float roadGrade = Mathf.Lerp(passFloor, 1f, roadCorridor);
                terrainH *= Mathf.Lerp(1f, roadGrade, Smoothstep(0f, 32f, wallDist));
            }

            // 6. South camera sightline clearance so the camera never clips into hills at any zoom/pan.
            if (worldXZ.y < -112f)
            {
                float dxFromCenter = Mathf.Abs(worldXZ.x - TownCenter.x);
                float southCorridorWeight = 1f - Smoothstep(155f, 390f, dxFromCenter);
                float distSouth = -112f - worldXZ.y;
                float sightlineCeiling = Mathf.Max(0f, distSouth * 0.36f - 22f);
                // Keep a gentle smooth cap in the far south so the road winds over soft hills without sheer notches.
                float farSouthLimit = distSouth > 520f ? Mathf.Min(115f, (distSouth - 520f) * 0.16f) : 0f;
                float ceiling = Mathf.Max(sightlineCeiling, farSouthLimit);
                float clampedH = Mathf.Max(0f, SmoothMin(terrainH, ceiling, 42f));
                terrainH = Mathf.Lerp(terrainH, clampedH, southCorridorWeight);
            }

            // Knolls and gentle swells keep the ground near the wall from reading as a flat lawn.
            float nearRelief = KnollHeight(worldXZ) + 5f * Smoothstep(0.38f, 0.7f, Fbm(worldXZ * 0.024f + new Vector2(8.1f, 44.7f)));
            terrainH += nearRelief
                * Smoothstep(14f, 27f, wallDist)
                * Smoothstep(11f, 30f, riverDist)
                * Smoothstep(8f, 26f, roadDist);

            float height = BaseGroundY + terrainH;

            // 7. Riverbed carving directly beneath the river water mesh outside the walls.
            float bankMask = 0f;
            if (wallDist > -0.5f)
            {
                float outsideBlend = Smoothstep(-0.5f, 3.5f, wallDist);
                float bedMask = 1f - Smoothstep(4.2f, 7.8f, riverDist);
                float bedTarget = waterY - 0.62f;
                if (bedMask > 0f)
                    height = Mathf.Lerp(height, Mathf.Min(height, bedTarget), bedMask * outsideBlend);

                float edgeNoise = (Noise(worldXZ * 0.11f + new Vector2(5.1f, 9.4f)) - 0.5f) * 2.2f;
                bankMask = (1f - Smoothstep(3.6f, 12.2f, riverDist + edgeNoise)) * Smoothstep(0.5f, 4.5f, wallDist);
            }

            // 8. Wall apron guarantee: no terrain above BaseGroundY inside or right on wall perimeter.
            if (wallDist <= 14f)
            {
                if (riverDist >= 7.8f || wallDist <= 0f)
                    height = BaseGroundY;
                else
                    height = Mathf.Min(height, BaseGroundY);
            }
            // Outside the carved riverbed, terrain must never dip below BaseGroundY (prevents SmoothMin cliff steps).
            if (riverDist >= 7.8f || wallDist <= 0f)
                height = Mathf.Max(height, BaseGroundY);
            // Tuck terrain vertices slightly inside the wall beneath town ground (Y=0) to avoid Z-fighting and sawtooth gaps.
            if (wallDist < -0.5f)
                height = Mathf.Lerp(BaseGroundY, -0.08f, Smoothstep(-0.5f, -3.5f, wallDist));
            // Along the entire exterior river channel itself, guarantee terrain stays strictly below waterY.
            if (wallDist > 4f && riverDist < 5.0f)
                height = Mathf.Min(height, waterY - 0.35f);

            // Dirt road mask starting at the gate paving and dissolving softly into the distant green pass.
            float roadNoise = (Noise(worldXZ * 0.14f + new Vector2(18.2f, 2.7f)) - 0.5f) * 1.4f;
            float roadFadeFar = 1f - Smoothstep(380f, 560f, wallDist);
            float roadMask = (1f - Smoothstep(3.2f, 7.6f, roadDist + roadNoise))
                * Smoothstep(-0.6f, 0f, wallDist)
                * Smoothstep(4.5f, 7.2f, riverDist)
                * roadFadeFar;

            float forestMask = WoodDensity(worldXZ) * (1f - roadMask) * (1f - bankMask);

            // Subtle ambient occlusion cue: valleys slightly darker, high open ridges brighter.
            float localLow = Mathf.Clamp01((terrainH - 4f) / 140f);
            float valleyOcc = Smoothstep(6f, 65f, riverDist);
            float ridgeAo = Mathf.Clamp01(0.76f + 0.16f * localLow + 0.08f * valleyOcc);

            return new TerrainSample
            {
                height = height,
                roadMask = Mathf.Clamp01(roadMask),
                bankMask = Mathf.Clamp01(bankMask),
                forestMask = Mathf.Clamp01(forestMask),
                ridgeAo = ridgeAo
            };
        }

        public static float DistanceToPolyline(Vector2 p, Vector2[] pts)
        {
            float best = float.PositiveInfinity;
            for (int i = 1; i < pts.Length; i++)
            {
                float d = DistanceToSegment(p, pts[i - 1], pts[i]);
                if (d < best) best = d;
            }
            return best;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        private static float SmoothMax(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(a, b, h) + k * h * (1f - h);
        }

        private static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash(Vector2 p)
        {
            float qx = Frac(p.x * 0.1031f);
            float qy = Frac(p.y * 0.1030f);
            float qz = Frac(p.x * 0.0973f);
            float dot = qx * (qy + 33.33f) + qy * (qz + 33.33f) + qz * (qx + 33.33f);
            qx += dot;
            qy += dot;
            qz += dot;
            return Frac((qx + qy) * qz);
        }

        private static float Frac(float v) => v - Mathf.Floor(v);

        public static float Noise(Vector2 p)
        {
            Vector2 i = new(Mathf.Floor(p.x), Mathf.Floor(p.y));
            Vector2 f = new(p.x - i.x, p.y - i.y);
            f.x = f.x * f.x * (3f - 2f * f.x);
            f.y = f.y * f.y * (3f - 2f * f.y);
            float a = Hash(i);
            float b = Hash(new Vector2(i.x + 1f, i.y));
            float c = Hash(new Vector2(i.x, i.y + 1f));
            float d = Hash(new Vector2(i.x + 1f, i.y + 1f));
            return Mathf.Lerp(Mathf.Lerp(a, b, f.x), Mathf.Lerp(c, d, f.x), f.y);
        }

        public static float Fbm(Vector2 p)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            for (int i = 0; i < 4; i++)
            {
                sum += Noise(p * freq + new Vector2(i * 11.3f, i * 7.1f)) * amp;
                freq *= 2.04f;
                amp *= 0.5f;
            }
            return sum;
        }

        private static float RidgedFbm(Vector2 p)
        {
            float sum = 0f;
            float amp = 0.52f;
            float freq = 1f;
            float weight = 1f;
            for (int i = 0; i < 4; i++)
            {
                float n = Noise(p * freq + new Vector2(i * 17.7f, i * 9.3f));
                float r = 1f - Mathf.Abs(2f * n - 1f);
                r = r * r;
                r *= weight;
                weight = Mathf.Clamp01(r * 1.45f);
                sum += r * amp;
                freq *= 2.1f;
                amp *= 0.5f;
            }
            return Mathf.Clamp01(sum * 1.05f);
        }
    }
}
