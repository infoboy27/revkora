"""Car body as one implicit surface: car-space metres, front -Y, up +Z. Only numpy, no Blender API.

Defaults describe the Kairo C1; a module in cars/ replaces any upper-case name here through configure().
"""
import numpy as np

FRONT, REAR, LENGTH, WIDTH, HEIGHT = -2.05, 1.88, 3.93, 1.72, 1.48
AXLES, WHEEL_R, ARCH_R = (-1.26, 1.26), 0.30, 0.365


def curve(*pts):
    """Monotone cubic through (t, value) points, constant outside."""
    t, v = np.array(pts, float).T
    h, d = np.diff(t), np.diff(v) / np.diff(t)
    m = np.zeros(len(t))
    for i in range(1, len(t) - 1):
        if d[i - 1] * d[i] > 0:
            a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (a + b) / (a / d[i - 1] + b / d[i])
    m[0], m[-1] = d[0], d[-1]

    def f(x):
        x = np.clip(x, t[0], t[-1])
        i = np.clip(np.searchsorted(t, x, "right") - 1, 0, len(h) - 1)
        s = (x - t[i]) / h[i]
        return (v[i] * (1 + 2 * s) * (1 - s) ** 2 + h[i] * m[i] * s * (1 - s) ** 2
                + v[i + 1] * s * s * (3 - 2 * s) + h[i] * m[i + 1] * s * s * (s - 1))
    return f


def step(a, b, x):
    s = np.clip((x - a) / (b - a), 0, 1)
    return s * s * (3 - 2 * s)


def smax(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.maximum(a, b) + h * h * k * 0.25


TOP = curve((-2.05, .745), (-1.93, .80), (-1.6, .885), (-1.2, .97), (-.92, 1.025), (-.80, 1.06), (-.5, 1.245), (-.2, 1.40),
            (0, 1.452), (.37, 1.48), (.9, 1.465), (1.32, 1.425), (1.7, 1.37))
CROWN = curve((-2.05, .12), (-1.2, .16), (-.85, .22), (-.5, .30), (0, .16), (1.3, .15))
PLAN = curve((-2.05, .80), (-1.6, .832), (-1.26, .838), (-.6, .832), (.3, .838), (1.0, .842), (1.26, .842), (1.6, .828), (1.88, .785))
# How far the side sits inside PLAN at each height: sill, door, shoulder, belt, glass, roof.
TUCK = curve((.15, .085), (.24, .03), (.36, .010), (.52, .016), (.66, .012), (.79, 0), (.87, .018), (.96, .075), (1.02, .145),
             (1.10, .185), (1.42, .315), (1.52, .37))
NOSE = curve((.15, -1.93), (.24, -2.02), (.40, -2.05), (.56, -2.048), (.70, -2.01), (.82, -1.93), (.95, -1.78))
TAIL = curve((.15, 1.76), (.26, 1.84), (.44, 1.88), (.60, 1.872), (.68, 1.835), (.84, 1.82), (.98, 1.765), (1.05, 1.715), (1.42, 1.44), (1.5, 1.36))
FLOOR = curve((-2.05, .20), (-1.6, .17), (1.5, .17), (1.88, .24))


CREASE = (.44, .13, -.9, .9)                     # height, rise, from y, to y
DOOR_Y = (-.92, -.70, .62, .86)                  # door hollow fades in and out between these
COWL = (-.84, -.95)
BOW = (.84, .16, .10)                            # nose sweep: half width, quadratic, sixth power
CORE = ((-.42, -1.50, .48), (.42, 1.28, .72))    # every surface point is visible from this inner box


def BELT(y, z):
    """Raises the height profile towards the tail."""
    return .10 * step(-.8, 1.3, y) * step(.78, .98, z)


def PINCH(y, z):
    return .05 * step(.5, 1.55, y) * step(1.0, 1.2, z)


def BULGE(x, y):
    return .010 * step(.50, .42, x) * step(-1.85, -1.6, y) * step(-.82, -.95, y)


def configure(car):
    """Takes the upper-case names a car module defines for this file."""
    for name in list(globals()):
        if name.isupper() and hasattr(car, name):
            globals()[name] = getattr(car, name)


def crease(y):
    """Height of the rising lower door crease."""
    return CREASE[0] + CREASE[1] * step(CREASE[2], CREASE[3], y)


def field(p, inset=0.0, hood_drop=0.0):
    """Signed value, negative inside. `inset` shrinks the body; `hood_drop` lowers the skin under the hood."""
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    half = PLAN(y) - TUCK(z - BELT(y, z)) - PINCH(y, z)
    for cy in AXLES:                                             # wheel-arch flares
        r = np.hypot(y - cy, z - WHEEL_R)
        half = half + .020 * np.exp(-((r - ARCH_R - .030) / .075) ** 2)
    door = step(DOOR_Y[0], DOOR_Y[1], y) * (1 - step(DOOR_Y[2], DOOR_Y[3], y))
    half = half - .030 * door * step(crease(y) + .035, crease(y) - .045, z) * step(.22, .36, z)
    top = TOP(y) - CROWN(y) * x * x + BULGE(x, y)
    top = top - hood_drop * step(COWL[0], COWL[1], y)
    slope = (TOP(y + .01) - TOP(y - .01)) / .02
    bow = (x / BOW[0]) ** 2
    nose = NOSE(z) + BOW[1] * bow + BOW[2] * bow ** 3
    tail = TAIL(z) - .07 * bow - .07 * bow ** 3
    f = smax((z - top) / np.sqrt(1 + slope ** 2), x - half, .075)
    f = smax(f, (nose - y) * .92, .05)
    f = smax(f, (y - tail) * .92, .06)
    return smax(f, FLOOR(y) - z, .04) + inset


def gradient(p, **kw):
    e, g = 1e-3, np.zeros_like(p)
    for i in range(3):
        d = np.zeros(3)
        d[i] = e
        g[:, i] = field(p + d, **kw) - field(p - d, **kw)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)


def relax(p, steps=3):
    for _ in range(steps):
        p = p - gradient(p) * np.clip(field(p), -.02, .02)[:, None]
    return p


def grid(ny, nx, nz, **kw):
    """Quad box grid cast outwards from an inner core onto the surface."""
    ax = [np.linspace(-.8, .8, nx + 1), np.linspace(FRONT + .07, REAR - .08, ny + 1), np.linspace(.20, 1.25, nz + 1)]
    lo, hi = np.array(CORE)
    index, pts, faces = {}, [], []

    def vert(i, j, k):
        if (i, j, k) not in index:
            index[i, j, k] = len(pts)
            pts.append((ax[0][i], ax[1][j], ax[2][k]))
        return index[i, j, k]

    for i in range(nx):
        for j in range(ny):
            faces.append([vert(i, j, nz), vert(i + 1, j, nz), vert(i + 1, j + 1, nz), vert(i, j + 1, nz)])
            faces.append([vert(i, j, 0), vert(i, j + 1, 0), vert(i + 1, j + 1, 0), vert(i + 1, j, 0)])
    for j in range(ny):
        for k in range(nz):
            faces.append([vert(nx, j, k), vert(nx, j + 1, k), vert(nx, j + 1, k + 1), vert(nx, j, k + 1)])
            faces.append([vert(0, j, k), vert(0, j, k + 1), vert(0, j + 1, k + 1), vert(0, j + 1, k)])
    for i in range(nx):
        for k in range(nz):
            faces.append([vert(i, 0, k), vert(i + 1, 0, k), vert(i + 1, 0, k + 1), vert(i, 0, k + 1)])
            faces.append([vert(i, ny, k), vert(i, ny, k + 1), vert(i + 1, ny, k + 1), vert(i + 1, ny, k)])
    box = np.array(pts)
    core = np.clip(box, lo, hi)
    ray = box - core
    ray /= np.linalg.norm(ray, axis=1, keepdims=True)
    a, b = np.zeros(len(box)), np.full(len(box), 1.6)
    for _ in range(40):
        m = (a + b) / 2
        inside = field(core + ray * m[:, None], **kw) < 0
        a, b = np.where(inside, m, a), np.where(inside, b, m)
    return core + ray * a[:, None], faces


def cast(axis, sign, u, v):
    """Surface point seen from outside along +/-axis. (u, v) are the other two coordinates in axis order."""
    u, v = np.broadcast_arrays(np.atleast_1d(np.asarray(u, float)), np.atleast_1d(np.asarray(v, float)))
    start = {0: 0.0, 1: CORE[0][1] + .1 if sign < 0 else CORE[1][1] - .08, 2: .7}[axis]
    others = [i for i in range(3) if i != axis]
    a, b = np.zeros(len(u)), np.full(len(u), 1.6)
    p = np.zeros((len(u), 3))
    p[:, others[0]], p[:, others[1]] = u, v
    for _ in range(40):
        m = (a + b) / 2
        p[:, axis] = start + sign * m
        inside = field(p) < 0
        a, b = np.where(inside, m, a), np.where(inside, b, m)
    p[:, axis] = start + sign * a
    return p
