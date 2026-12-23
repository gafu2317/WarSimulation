"""Core bmesh geometry builder for GrandStudyV2.

Every primitive builds vertices in world/asset space with scale=(1,1,1),
clean outward normals, finite UVs, and merges parts by material into a
handful of clean draw-call-friendly meshes per asset collection.
"""
from __future__ import annotations

import math
from collections import defaultdict
import bpy
import bmesh
from mathutils import Matrix, Vector


def _cubic_interp(p0: Vector, p1: Vector, p2: Vector, p3: Vector, t: float) -> Vector:
    """Catmull-Rom spline interpolation between p1 and p2."""
    t2 = t * t
    t3 = t2 * t
    return 0.5 * (
        (2.0 * p1)
        + (-p0 + p2) * t
        + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
        + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
    )


def sample_smooth_curve(points: list[tuple[float, float, float] | Vector], samples_per_seg: int = 8,
                        closed: bool = False) -> list[Vector]:
    pts = [Vector(p) for p in points]
    n = len(pts)
    if n <= 2 or samples_per_seg <= 1:
        return pts
    out: list[Vector] = []
    seg_count = n if closed else n - 1
    for i in range(seg_count):
        if closed:
            p0 = pts[(i - 1) % n]
            p1 = pts[i]
            p2 = pts[(i + 1) % n]
            p3 = pts[(i + 2) % n]
        else:
            p0 = pts[max(0, i - 1)]
            p1 = pts[i]
            p2 = pts[min(n - 1, i + 1)]
            p3 = pts[min(n - 1, i + 2)]
        end_j = samples_per_seg if (closed or i < seg_count - 1) else samples_per_seg + 1
        for j in range(end_j):
            t = j / samples_per_seg
            if not closed and i == seg_count - 1 and j == samples_per_seg:
                out.append(p2.copy())
            else:
                out.append(_cubic_interp(p0, p1, p2, p3, t))
    return out


class AssetBuilder:
    """Accumulates clean bmesh primitives per material, then finalizes a collection."""

    def __init__(self, name: str, category: str, materials: dict[str, bpy.types.Material]):
        self.name = name
        self.category = category
        self.materials = materials
        # mat_name -> bmesh
        self._bms: dict[str, bmesh.types.BMesh] = {}
        self._smooth_flags: dict[str, list[bool]] = defaultdict(list)

    def _get_bm(self, mat: str) -> bmesh.types.BMesh:
        if mat not in self._bms:
            bm = bmesh.new()
            bm.loops.layers.uv.new("UVMap")
            self._bms[mat] = bm
        return self._bms[mat]

    def _append_part(self, src: bmesh.types.BMesh, mat: str, smooth: bool = False,
                     ensure_outward_closed: bool = True) -> None:
        """Validate normals on isolated part, then merge into material bmesh."""
        src.verts.ensure_lookup_table()
        src.faces.ensure_lookup_table()
        if not src.faces:
            src.free()
            return
        if ensure_outward_closed:
            is_closed = all(len(e.link_faces) == 2 for e in src.edges)
            if is_closed:
                bmesh.ops.recalc_face_normals(src, faces=src.faces[:])
                ref = src.verts[0].co
                vol = 0.0
                for f in src.faces:
                    vs = [v.co - ref for v in f.verts]
                    for i in range(1, len(vs) - 1):
                        vol += vs[0].dot(vs[i].cross(vs[i + 1])) / 6.0
                if vol < 0.0:
                    bmesh.ops.reverse_faces(src, faces=src.faces[:])
        src.verts.index_update()
        src.verts.ensure_lookup_table()
        dst = self._get_bm(mat)
        src_uv = src.loops.layers.uv.active
        dst_uv = dst.loops.layers.uv.active
        vmap = {v: dst.verts.new(v.co) for v in src.verts}
        for f in src.faces:
            try:
                nf = dst.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.smooth = smooth
            if src_uv is not None:
                for sl, dl in zip(f.loops, nf.loops):
                    dl[dst_uv].uv = sl[src_uv].uv
            else:
                for dl in nf.loops:
                    dl[dst_uv].uv = (0.0, 0.0)
        src.free()

    @staticmethod
    def _apply_box_uv(bm: bmesh.types.BMesh, uv_scale: float = 1.0, origin: Vector | None = None,
                      uv_mode: str = "box", uv_bounds: tuple[Vector, Vector] | None = None) -> None:
        uv_layer = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
        if uv_mode == "unit_top":
            mn, mx = uv_bounds if uv_bounds else (
                Vector((min(v.co.x for v in bm.verts), min(v.co.y for v in bm.verts), min(v.co.z for v in bm.verts))),
                Vector((max(v.co.x for v in bm.verts), max(v.co.y for v in bm.verts), max(v.co.z for v in bm.verts))),
            )
            sx = max(mx.x - mn.x, 1e-6)
            sy = max(mx.y - mn.y, 1e-6)
            sz = max(mx.z - mn.z, 1e-6)
            for f in bm.faces:
                n = f.normal
                if abs(n.z) >= abs(n.x) and abs(n.z) >= abs(n.y):
                    for l in f.loops:
                        l[uv_layer].uv = ((l.vert.co.x - mn.x) / sx, (l.vert.co.y - mn.y) / sy)
                elif abs(n.y) >= abs(n.x):
                    for l in f.loops:
                        l[uv_layer].uv = ((l.vert.co.x - mn.x) / sx, (l.vert.co.z - mn.z) / sz)
                else:
                    for l in f.loops:
                        l[uv_layer].uv = ((l.vert.co.y - mn.y) / sy, (l.vert.co.z - mn.z) / sz)
            return
        ox, oy, oz = (origin.x, origin.y, origin.z) if origin else (0.0, 0.0, 0.0)
        inv = 1.0 / max(uv_scale, 1e-6)
        for f in bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            if az >= ax and az >= ay:
                for l in f.loops:
                    l[uv_layer].uv = ((l.vert.co.x - ox) * inv, (l.vert.co.y - oy) * inv)
            elif ay >= ax:
                for l in f.loops:
                    l[uv_layer].uv = ((l.vert.co.x - ox) * inv, (l.vert.co.z - oz) * inv)
            else:
                for l in f.loops:
                    l[uv_layer].uv = ((l.vert.co.y - oy) * inv, (l.vert.co.z - oz) * inv)

    def add_box(self, center: tuple[float, float, float] | Vector, size: tuple[float, float, float],
                mat: str, bevel: float = 0.0, segs: int = 2, rot: Matrix | None = None,
                uv_scale: float = 1.0, uv_mode: str = "box", smooth: bool = False,
                grain_along: str = "Z") -> None:
        sx, sy, sz = size
        if sx <= 1e-6 or sy <= 1e-6 or sz <= 1e-6:
            return
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Diagonal((sx, sy, sz, 1.0)))
        if bevel > 0.0:
            max_b = min(sx, sy, sz) * 0.42
            bmesh.ops.bevel(
                bm,
                geom=bm.edges[:],
                offset=min(bevel, max_b),
                offset_type="OFFSET",
                segments=segs,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )
            smooth = segs >= 2
        bm.normal_update()
        mn = Vector((-sx * 0.5, -sy * 0.5, -sz * 0.5))
        mx = Vector((sx * 0.5, sy * 0.5, sz * 0.5))
        if uv_mode == "unit_top":
            self._apply_box_uv(bm, uv_scale, uv_mode="unit_top", uv_bounds=(mn, mx))
        else:
            uv_layer = bm.loops.layers.uv.new("UVMap")
            inv = 1.0 / max(uv_scale, 1e-6)
            for f in bm.faces:
                n = f.normal
                ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
                if az >= ax and az >= ay:
                    for l in f.loops:
                        u, v = l.vert.co.x * inv, l.vert.co.y * inv
                        l[uv_layer].uv = (v, u) if grain_along == "X" else (u, v)
                elif ay >= ax:
                    for l in f.loops:
                        u, v = l.vert.co.x * inv, l.vert.co.z * inv
                        l[uv_layer].uv = (v, u) if grain_along == "X" else (u, v)
                else:
                    for l in f.loops:
                        u, v = l.vert.co.y * inv, l.vert.co.z * inv
                        l[uv_layer].uv = (v, u) if grain_along == "Y" else (u, v)
        mat_x = Matrix.Translation(Vector(center))
        if rot is not None:
            mat_x = mat_x @ (rot.to_4x4() if len(rot) == 3 else rot)
        bmesh.ops.transform(bm, matrix=mat_x, verts=bm.verts[:])
        self._append_part(bm, mat, smooth=smooth)

    def add_quad_box_uv(self, verts_4: list[tuple[float, float, float] | Vector], mat: str,
                        uvs_4: list[tuple[float, float]] | None = None, smooth: bool = False) -> None:
        """Single planar quad with explicit winding (normal points toward viewer when CCW)."""
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        vs = [bm.verts.new(Vector(p)) for p in verts_4]
        f = bm.faces.new(vs)
        coords = uvs_4 if uvs_4 is not None else [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
        for l, uv in zip(f.loops, coords):
            l[uv_layer].uv = uv
        self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=False)

    def add_prism_extrude(self, profile_2d: list[tuple[float, float]], axis_start: float, axis_end: float,
                          mat: str, plane: str = "XZ", smooth: bool = False,
                          uv_scale: float = 1.0, cap_ends: bool = True,
                          rot: Matrix | None = None, offset: tuple[float, float, float] = (0.0, 0.0, 0.0)) -> None:
        """Extrude a 2D closed polygon profile linearly along the orthogonal axis.
        plane='XZ' extrudes along Y; 'YZ' extrudes along X; 'XY' extrudes along Z.
        """
        n = len(profile_2d)
        if n < 3:
            return
        # Ensure CCW area in 2D
        area = sum(profile_2d[i][0] * profile_2d[(i + 1) % n][1] - profile_2d[(i + 1) % n][0] * profile_2d[i][1] for i in range(n))
        prof = list(profile_2d) if area > 0 else list(reversed(profile_2d))

        def to_3d(a: float, b: float, t: float) -> Vector:
            if plane == "XZ":
                return Vector((a, t, b))
            if plane == "YZ":
                return Vector((t, a, b))
            return Vector((a, b, t))

        bm = bmesh.new()
        ring0 = [bm.verts.new(to_3d(p[0], p[1], axis_start)) for p in prof]
        ring1 = [bm.verts.new(to_3d(p[0], p[1], axis_end)) for p in prof]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new([ring0[i], ring0[j], ring1[j], ring1[i]])
        if cap_ends:
            bm.faces.new(list(reversed(ring0)))
            bm.faces.new(ring1)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.normal_update()
        # Triangulate n-gon caps so zero n-gons remain
        if cap_ends and n > 4:
            ngons = [f for f in bm.faces if len(f.verts) > 4]
            if ngons:
                bmesh.ops.triangulate(bm, faces=ngons)
        self._apply_box_uv(bm, uv_scale)
        xform = Matrix.Translation(Vector(offset))
        if rot is not None:
            xform = xform @ (rot.to_4x4() if len(rot) == 3 else rot)
        bmesh.ops.transform(bm, matrix=xform, verts=bm.verts[:])
        self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=cap_ends)

    def add_lathe(self, profile_rz: list[tuple[float, float]], center: tuple[float, float, float] | Vector = (0, 0, 0),
                  mat: str = "Walnut", segs: int = 24, smooth: bool = True,
                  cap_bottom: bool = True, cap_top: bool = True, rot: Matrix | None = None,
                  uv_scale_v: float = 1.0, uv_unit_v: bool = False, uv_turns: float = 1.0,
                  close_hollow: bool = False) -> None:
        """Revolve (radius, z) profile around local Z axis.
        Automatically collapses zero/near-zero radius endpoints cleanly without degenerate tris.
        """
        prof = [(max(0.0, float(r)), float(z)) for r, z in profile_rz]
        if len(prof) < 2:
            return
        # If caller supplied a non-closed profile and wants closed solid, snap caps cleanly
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        rings: list[list[bmesh.types.BMVert] | bmesh.types.BMVert] = []
        arc = [0.0]
        for i in range(1, len(prof)):
            dr = prof[i][0] - prof[i - 1][0]
            dz = prof[i][1] - prof[i - 1][1]
            arc.append(arc[-1] + math.hypot(dr, dz))
        total_arc = max(arc[-1], 1e-6)

        for r, z in prof:
            if r < 1e-5:
                rings.append(bm.verts.new(Vector((0.0, 0.0, z))))
            else:
                ring = [
                    bm.verts.new(Vector((r * math.cos(i * math.tau / segs), r * math.sin(i * math.tau / segs), z)))
                    for i in range(segs)
                ]
                rings.append(ring)

        for k in range(len(rings) - 1):
            r0, r1 = rings[k], rings[k + 1]
            v0 = arc[k] / total_arc if uv_unit_v else arc[k] / max(uv_scale_v, 1e-6)
            v1 = arc[k + 1] / total_arc if uv_unit_v else arc[k + 1] / max(uv_scale_v, 1e-6)
            if isinstance(r0, bmesh.types.BMVert) and isinstance(r1, bmesh.types.BMVert):
                continue
            elif isinstance(r0, bmesh.types.BMVert):
                for i in range(segs):
                    j = (i + 1) % segs
                    f = bm.faces.new([r0, r1[j], r1[i]])
                    u0, u1 = (i / segs) * uv_turns, ((i + 1) / segs) * uv_turns
                    for l, uv in zip(f.loops, [((u0 + u1) * 0.5, v0), (u1, v1), (u0, v1)]):
                        l[uv_layer].uv = uv
            elif isinstance(r1, bmesh.types.BMVert):
                for i in range(segs):
                    j = (i + 1) % segs
                    f = bm.faces.new([r0[i], r0[j], r1])
                    u0, u1 = (i / segs) * uv_turns, ((i + 1) / segs) * uv_turns
                    for l, uv in zip(f.loops, [(u0, v0), (u1, v0), ((u0 + u1) * 0.5, v1)]):
                        l[uv_layer].uv = uv
            else:
                for i in range(segs):
                    j = (i + 1) % segs
                    f = bm.faces.new([r0[i], r0[j], r1[j], r1[i]])
                    u0, u1 = (i / segs) * uv_turns, ((i + 1) / segs) * uv_turns
                    for l, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                        l[uv_layer].uv = uv

        # Add clean triangular fan caps when endpoints have radius > 0
        if cap_bottom and isinstance(rings[0], list):
            c_bot = bm.verts.new(Vector((0.0, 0.0, prof[0][1])))
            rb = rings[0]
            for i in range(segs):
                j = (i + 1) % segs
                f = bm.faces.new([c_bot, rb[j], rb[i]])
                for l in f.loops:
                    l[uv_layer].uv = (0.5 + l.vert.co.x / max(2.0 * prof[0][0], 1e-4), 0.5 + l.vert.co.y / max(2.0 * prof[0][0], 1e-4))
        if cap_top and isinstance(rings[-1], list):
            c_top = bm.verts.new(Vector((0.0, 0.0, prof[-1][1])))
            rt = rings[-1]
            for i in range(segs):
                j = (i + 1) % segs
                f = bm.faces.new([c_top, rt[i], rt[j]])
                for l in f.loops:
                    l[uv_layer].uv = (0.5 + l.vert.co.x / max(2.0 * prof[-1][0], 1e-4), 0.5 + l.vert.co.y / max(2.0 * prof[-1][0], 1e-4))

        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        xform = Matrix.Translation(Vector(center))
        if rot is not None:
            xform = xform @ (rot.to_4x4() if len(rot) == 3 else rot)
        bmesh.ops.transform(bm, matrix=xform, verts=bm.verts[:])
        self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=(cap_bottom and cap_top))

    def add_sweep_tube(self, points: list[tuple[float, float, float] | Vector],
                       radii: float | list[float], mat: str, segs: int = 10,
                       closed: bool = False, cap_ends: bool = True, smooth: bool = True,
                       interp_per_seg: int = 6, rot: Matrix | None = None,
                       offset: tuple[float, float, float] = (0.0, 0.0, 0.0),
                       uv_scale: float = 0.5) -> None:
        """Sweep circular cross-section along a smooth Catmull-Rom curve using parallel-transport frames."""
        pts = sample_smooth_curve(points, interp_per_seg, closed=closed) if interp_per_seg > 1 else [Vector(p) for p in points]
        n = len(pts)
        if n < 2:
            return
        if isinstance(radii, (int, float)):
            rads = [float(radii)] * n
        else:
            # Interpolate radii list onto sampled curve length
            src_r = [float(x) for x in radii]
            rads = []
            for i in range(n):
                u = i / max(1, n - (0 if closed else 1)) * (len(src_r) - 1)
                i0 = min(len(src_r) - 1, int(u))
                i1 = min(len(src_r) - 1, i0 + 1)
                f = u - i0
                rads.append(src_r[i0] * (1.0 - f) + src_r[i1] * f)

        # Compute tangents
        tans: list[Vector] = []
        for i in range(n):
            if closed:
                t = pts[(i + 1) % n] - pts[(i - 1) % n]
            elif i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            if t.length < 1e-7:
                t = Vector((0, 0, 1))
            tans.append(t.normalized())

        # Parallel transport frame to prevent twisting
        ref = Vector((0, 0, 1)) if abs(tans[0].z) < 0.9 else Vector((1, 0, 0))
        u_vec = tans[0].cross(ref).normalized()
        v_vec = tans[0].cross(u_vec).normalized()
        frames: list[tuple[Vector, Vector]] = [(u_vec, v_vec)]
        for i in range(1, n):
            prev_t = tans[i - 1]
            curr_t = tans[i]
            axis = prev_t.cross(curr_t)
            if axis.length > 1e-6:
                ang = prev_t.angle(curr_t)
                q = Matrix.Rotation(ang, 3, axis.normalized())
                u_vec = (q @ u_vec).normalized()
            u_vec = (u_vec - curr_t * u_vec.dot(curr_t)).normalized()
            v_vec = curr_t.cross(u_vec).normalized()
            frames.append((u_vec, v_vec))

        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        rings: list[list[bmesh.types.BMVert]] = []
        arc = [0.0]
        for i in range(1, n):
            arc.append(arc[-1] + (pts[i] - pts[i - 1]).length)

        for i in range(n):
            p = pts[i]
            r = max(rads[i], 1e-5)
            uv_a, uv_b = frames[i]
            ring = [
                bm.verts.new(p + r * (math.cos(k * math.tau / segs) * uv_a + math.sin(k * math.tau / segs) * uv_b))
                for k in range(segs)
            ]
            rings.append(ring)

        seg_count = n if closed else n - 1
        for i in range(seg_count):
            r0 = rings[i]
            r1 = rings[(i + 1) % n]
            v0 = arc[i] / max(uv_scale, 1e-5)
            v1 = (arc[i + 1] if i + 1 < n else arc[-1] + (pts[0] - pts[-1]).length) / max(uv_scale, 1e-5)
            for k in range(segs):
                kk = (k + 1) % segs
                f = bm.faces.new([r0[k], r0[kk], r1[kk], r1[k]])
                u0, u1 = k / segs, (k + 1) / segs
                for l, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    l[uv_layer].uv = uv

        if not closed and cap_ends:
            c0 = bm.verts.new(pts[0])
            for k in range(segs):
                kk = (k + 1) % segs
                f = bm.faces.new([c0, rings[0][kk], rings[0][k]])
                for l in f.loops:
                    ang = math.atan2(l.vert.co.y - pts[0].y, l.vert.co.x - pts[0].x) if l.vert is not c0 else 0.0
                    l[uv_layer].uv = (0.5, 0.5) if l.vert is c0 else (0.5 + 0.4 * math.cos(ang), 0.5 + 0.4 * math.sin(ang))
            c1 = bm.verts.new(pts[-1])
            for k in range(segs):
                kk = (k + 1) % segs
                f = bm.faces.new([c1, rings[-1][k], rings[-1][kk]])
                for l in f.loops:
                    ang = math.atan2(l.vert.co.y - pts[-1].y, l.vert.co.x - pts[-1].x) if l.vert is not c1 else 0.0
                    l[uv_layer].uv = (0.5, 0.5) if l.vert is c1 else (0.5 + 0.4 * math.cos(ang), 0.5 + 0.4 * math.sin(ang))

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        xform = Matrix.Translation(Vector(offset))
        if rot is not None:
            xform = xform @ (rot.to_4x4() if len(rot) == 3 else rot)
        bmesh.ops.transform(bm, matrix=xform, verts=bm.verts[:])
        self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=(closed or cap_ends))

    def add_grid_mesh(self, grid: list[list[Vector]], mat: str, smooth: bool = True,
                      solidify: float = 0.0, uv_range: tuple[float, float, float, float] = (0.0, 1.0, 0.0, 1.0),
                      swap_uv: bool = False) -> None:
        """Build a parametric surface from rows x cols grid of Vectors.
        If solidify > 0, extrudes into a watertight thick shell so backface culling always looks clean.
        """
        rows = len(grid)
        cols = len(grid[0])
        u0, u1, v0, v1 = uv_range
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")

        def uv_at(r: int, c: int) -> tuple[float, float]:
            fu = c / max(1, cols - 1)
            fv = r / max(1, rows - 1)
            uu = u0 + (u1 - u0) * fu
            vv = v0 + (v1 - v0) * fv
            return (vv, uu) if swap_uv else (uu, vv)

        if solidify <= 0.0:
            vs = [[bm.verts.new(Vector(grid[r][c])) for c in range(cols)] for r in range(rows)]
            for r in range(rows - 1):
                for c in range(cols - 1):
                    f = bm.faces.new([vs[r][c], vs[r][c + 1], vs[r + 1][c + 1], vs[r + 1][c]])
                    for l, uv in zip(f.loops, [uv_at(r, c), uv_at(r, c + 1), uv_at(r + 1, c + 1), uv_at(r + 1, c)]):
                        l[uv_layer].uv = uv
            self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=False)
            return

        # Compute vertex normals for watertight offset shell
        norms = [[Vector((0, 0, 0)) for _ in range(cols)] for _ in range(rows)]
        for r in range(rows):
            for c in range(cols):
                du = Vector(grid[r][min(cols - 1, c + 1)]) - Vector(grid[r][max(0, c - 1)])
                dv = Vector(grid[min(rows - 1, r + 1)][c]) - Vector(grid[max(0, r - 1)][c])
                n = du.cross(dv)
                norms[r][c] = n.normalized() if n.length > 1e-8 else Vector((0, 0, 1))
        half = solidify * 0.5
        vf = [[bm.verts.new(Vector(grid[r][c]) + norms[r][c] * half) for c in range(cols)] for r in range(rows)]
        vb = [[bm.verts.new(Vector(grid[r][c]) - norms[r][c] * half) for c in range(cols)] for r in range(rows)]
        for r in range(rows - 1):
            for c in range(cols - 1):
                ff = bm.faces.new([vf[r][c], vf[r][c + 1], vf[r + 1][c + 1], vf[r + 1][c]])
                for l, uv in zip(ff.loops, [uv_at(r, c), uv_at(r, c + 1), uv_at(r + 1, c + 1), uv_at(r + 1, c)]):
                    l[uv_layer].uv = uv
                fb = bm.faces.new([vb[r][c], vb[r + 1][c], vb[r + 1][c + 1], vb[r][c + 1]])
                for l, uv in zip(fb.loops, [uv_at(r, c), uv_at(r + 1, c), uv_at(r + 1, c + 1), uv_at(r, c + 1)]):
                    l[uv_layer].uv = uv
        # Stitch four borders
        for c in range(cols - 1):
            bm.faces.new([vb[0][c], vb[0][c + 1], vf[0][c + 1], vf[0][c]])
            bm.faces.new([vf[rows - 1][c], vf[rows - 1][c + 1], vb[rows - 1][c + 1], vb[rows - 1][c]])
        for r in range(rows - 1):
            bm.faces.new([vf[r][0], vf[r + 1][0], vb[r + 1][0], vb[r][0]])
            bm.faces.new([vb[r][cols - 1], vb[r + 1][cols - 1], vf[r + 1][cols - 1], vf[r][cols - 1]])
        # Ensure edge faces have valid UVs
        for f in bm.faces:
            if all(l[uv_layer].uv.length == 0.0 for l in f.loops):
                for idx, l in enumerate(f.loops):
                    l[uv_layer].uv = (idx in (1, 2), idx in (2, 3))
        self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=True)

    def add_uv_sphere(self, center: tuple[float, float, float] | Vector, radii: tuple[float, float, float],
                      mat: str, segs: int = 32, rings: int = 18, smooth: bool = True,
                      rot: Matrix | None = None) -> None:
        rx, ry, rz = radii
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        south = bm.verts.new(Vector((0.0, 0.0, -rz)))
        north = bm.verts.new(Vector((0.0, 0.0, rz)))
        lat_rings: list[list[bmesh.types.BMVert]] = []
        for j in range(1, rings):
            phi = -math.pi * 0.5 + math.pi * j / rings
            cp, sp = math.cos(phi), math.sin(phi)
            row = [
                bm.verts.new(Vector((rx * cp * math.cos(i * math.tau / segs),
                                     ry * cp * math.sin(i * math.tau / segs),
                                     rz * sp)))
                for i in range(segs)
            ]
            lat_rings.append(row)
        # South cap
        for i in range(segs):
            k = (i + 1) % segs
            u0, u1 = i / segs, (i + 1) / segs
            v1 = 1.0 / rings
            f = bm.faces.new([south, lat_rings[0][k], lat_rings[0][i]])
            for l, uv in zip(f.loops, [((u0 + u1) * 0.5, 0.0), (u1, v1), (u0, v1)]):
                l[uv_layer].uv = uv
        # Middle quads
        for j in range(len(lat_rings) - 1):
            v0, v1 = (j + 1) / rings, (j + 2) / rings
            r0, r1 = lat_rings[j], lat_rings[j + 1]
            for i in range(segs):
                k = (i + 1) % segs
                u0, u1 = i / segs, (i + 1) / segs
                f = bm.faces.new([r0[i], r0[k], r1[k], r1[i]])
                for l, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    l[uv_layer].uv = uv
        # North cap
        v0 = (rings - 1) / rings
        top = lat_rings[-1]
        for i in range(segs):
            k = (i + 1) % segs
            u0, u1 = i / segs, (i + 1) / segs
            f = bm.faces.new([north, top[i], top[k]])
            for l, uv in zip(f.loops, [((u0 + u1) * 0.5, 1.0), (u0, v0), (u1, v0)]):
                l[uv_layer].uv = uv
        xform = Matrix.Translation(Vector(center))
        if rot is not None:
            xform = xform @ (rot.to_4x4() if len(rot) == 3 else rot)
        bmesh.ops.transform(bm, matrix=xform, verts=bm.verts[:])
        self._append_part(bm, mat, smooth=smooth, ensure_outward_closed=True)

    def add_profile_frame_rect(self, center: tuple[float, float, float], width: float, height: float,
                               depth: float, border: float, mat: str, uv_mode: str = "gilt_frame") -> None:
        """Four mitered beveled frame rails surrounding an opening (zero overlap at corners)."""
        cx, cy, cz = center
        hw, hh = width * 0.5, height * 0.5
        iw, ih = hw - border, hh - border
        y0, y1 = cy - depth * 0.5, cy + depth * 0.5
        # Mitered ring of 4 trapezoids around Y axis (outer & inner loops)
        outer = [(cx - hw, cz - hh), (cx + hw, cz - hh), (cx + hw, cz + hh), (cx - hw, cz + hh)]
        inner = [(cx - iw, cz - ih), (cx + iw, cz - ih), (cx + iw, cz + ih), (cx - iw, cz + ih)]
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        lip = depth * 0.16
        for side in range(4):
            nxt = (side + 1) % 4
            ox0, oz0 = outer[side]
            ox1, oz1 = outer[nxt]
            ix0, iz0 = inner[side]
            ix1, iz1 = inner[nxt]
            def lerp_p(t: float) -> tuple[tuple[float, float], tuple[float, float]]:
                return (
                    (ox0 + (ix0 - ox0) * t, oz0 + (iz0 - oz0) * t),
                    (ox1 + (ix1 - ox1) * t, oz1 + (iz1 - oz1) * t),
                )
            p_mid0, p_mid1 = lerp_p(0.55)
            p_rid0, p_rid1 = lerp_p(0.28)
            pts0 = [
                Vector((ox0, y1, oz0)),
                Vector((ox0, y0 + lip * 0.6, oz0)),
                Vector((p_rid0[0], y0 - lip, p_rid0[1])),
                Vector((p_mid0[0], y0, p_mid0[1])),
                Vector((ix0, y0 + lip * 0.9, iz0)),
                Vector((ix0, y1, iz0)),
            ]
            pts1 = [
                Vector((ox1, y1, oz1)),
                Vector((ox1, y0 + lip * 0.6, oz1)),
                Vector((p_rid1[0], y0 - lip, p_rid1[1])),
                Vector((p_mid1[0], y0, p_mid1[1])),
                Vector((ix1, y0 + lip * 0.9, iz1)),
                Vector((ix1, y1, iz1)),
            ]
            vs0 = [bm.verts.new(p) for p in pts0]
            vs1 = [bm.verts.new(p) for p in pts1]
            edge_len = math.hypot(ox1 - ox0, oz1 - oz0)
            u_rep = max(1.0, round(edge_len / 0.25))
            v_coords = [0.0, 0.14, 0.42, 0.68, 0.90, 1.0]
            for k in range(len(pts0)):
                kn = (k + 1) % len(pts0)
                f = bm.faces.new([vs0[k], vs1[k], vs1[kn], vs0[kn]])
                for l, uv in zip(f.loops, [(0.0, v_coords[k]), (u_rep, v_coords[k]), (u_rep, v_coords[kn]), (0.0, v_coords[kn])]):
                    l[uv_layer].uv = uv
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        self._append_part(bm, mat, smooth=False, ensure_outward_closed=True)

    def add_leaf_blade(self, start: Vector, end: Vector, width: float, mat: str,
                       arch: float = 0.03, droop: float = 0.04, twist: float = 0.0,
                       rows: int = 8, cols: int = 4, thickness: float = 0.0025,
                       serrate: float = 0.0) -> None:
        a, b = Vector(start), Vector(end)
        d = b - a
        if d.length < 1e-4:
            return
        side = d.cross(Vector((0, 0, 1)))
        if side.length < 1e-4:
            side = Vector((1, 0, 0))
        side.normalize()
        up = side.cross(d).normalized()
        if up.z < 0:
            up = -up
        grid: list[list[Vector]] = []
        for r in range(rows + 1):
            t = r / rows
            c = a + d * t + Vector((0, 0, arch * math.sin(math.pi * t) - droop * (t * t)))
            w = max(0.004, width * (math.sin(math.pi * t) ** 0.72) * (0.9 + 0.1 * t))
            if serrate > 0:
                w *= 1.0 + serrate * math.sin(t * math.pi * 6.0)
            row_pts: list[Vector] = []
            for ci in range(cols + 1):
                u = -1.0 + 2.0 * ci / cols
                pt = c + side * (w * u * 0.5) + up * (w * (0.14 * abs(u) + 0.08 * u * math.sin(t * math.pi + twist)))
                row_pts.append(pt)
            grid.append(row_pts)
        self.add_grid_mesh(grid, mat, smooth=True, solidify=thickness)

    def finalize(self) -> bpy.types.Collection:
        col = bpy.data.collections.new(self.name)
        col.use_fake_user = True
        col["category"] = self.category
        col["units"] = "metres"
        for mat_name, bm in self._bms.items():
            if not bm.faces:
                bm.free()
                continue
            bm.normal_update()
            mesh_name = f"{self.name}_{mat_name}".replace(" ", "_")
            me = bpy.data.meshes.new(mesh_name)
            bm.to_mesh(me)
            bm.free()
            me.materials.append(self.materials[mat_name])
            me.update()
            obj = bpy.data.objects.new(mesh_name, me)
            col.objects.link(obj)
        col.asset_mark()
        if col.asset_data:
            col.asset_data.description = f"{self.category} | GrandStudyV2 metre-scale asset"
        self._bms.clear()
        return col
