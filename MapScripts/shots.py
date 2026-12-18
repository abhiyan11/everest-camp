"""Named camera views. eye = (x, y, height above ground, or absolute z if > 1000). look = (compass azimuth, pitch). sun = (azimuth, elevation)."""
SHOTS = {
    'village': dict(eye=(-430, -150, 24), look=(112, 3), lens=26, sun=(222, 30), fog=(4.5e-5, 2.5e-4), clear=45),
    'lake': dict(eye=(395, -1290, 3072), look=(47, 4), lens=24, sun=(205, 36), fog=(5e-5, 7e-4), clear=25, mist_top=230),
    'meadow': dict(eye=(-285, 818, .72), look=(108, 10), lens=24, sun=(121, 27), fog=(6e-5, 5e-4), clear=8, sun_c=(1, .9, .74), glow=.09),
    'shrine': dict(eye=(5064, 3112, 1.7), look=(166, 12), lens=24, sun=(255, 27), fog=(5e-5, 5e-4), clear=9),
    'pines': dict(eye=(2936, 2306, 4.5), look=(22, 9), lens=26, sun=(135, 38), fog=(7e-5, 7e-4), clear=8),
    'aerial': dict(eye=(-1900, -2500, 4450), look=(62, -8), lens=24, sun=(222, 27), fog=(4.5e-5, 6e-4)),
    'monastery': dict(eye=(-36, -362, 3.2), look=(112, 10), lens=24, sun=(238, 34), fog=(5e-5, 2e-4), clear=14),
    'street': dict(eye=(-208, -196, 1.9), look=(292, 2), lens=22, sun=(205, 42), fog=(5e-5, 1.5e-4), clear=6),
}
