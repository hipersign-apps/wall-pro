# Invented sample pictures for the Sign Pro manual's demo site ("Lumen Coffee", a made-up coffee chain).
import cairocffi as cairo, math, os, random
import os
HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('GUIDE_WORK', '/tmp/guide-work')
OUT = os.path.join(WORK, 'pics'); os.makedirs(OUT, exist_ok=True)
W, H = 1920, 1080

def grad(c, w, h, stops, angle=0.6):
    g = cairo.LinearGradient(0, 0, w * math.cos(angle), h * math.sin(angle) + h * 0.3)
    for o, col in stops: g.add_color_stop_rgb(o, *col)
    c.set_source(g); c.rectangle(0, 0, w, h); c.fill()

def hexc(h): h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))

def text(c, s, x, y, size, col='#ffffff', weight='Bold', font='Poppins', alpha=1.0):
    c.select_font_face(font, cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD if weight == 'Bold' else cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(size); r, g, b = hexc(col); c.set_source_rgba(r, g, b, alpha); c.move_to(x, y); c.show_text(s)

def cup(c, cx, cy, s, body='#f6efe6', coffee='#6b3e26', steam=True):
    # a simple latte cup with saucer
    r, g, b = hexc('#e8dccd'); c.set_source_rgb(r, g, b); c.save(); c.translate(cx, cy + s * 0.62); c.scale(1, 0.22); c.arc(0, 0, s * 0.95, 0, 2 * math.pi); c.restore(); c.fill()
    r, g, b = hexc(body); c.set_source_rgb(r, g, b)
    c.move_to(cx - s * 0.62, cy - s * 0.2); c.curve_to(cx - s * 0.6, cy + s * 0.55, cx - s * 0.3, cy + s * 0.62, cx, cy + s * 0.62)
    c.curve_to(cx + s * 0.3, cy + s * 0.62, cx + s * 0.6, cy + s * 0.55, cx + s * 0.62, cy - s * 0.2); c.close_path(); c.fill()
    c.set_line_width(s * 0.09); c.arc(cx + s * 0.68, cy + s * 0.12, s * 0.2, -1.6, 1.6); c.stroke()
    r, g, b = hexc(coffee); c.set_source_rgb(r, g, b); c.save(); c.translate(cx, cy - s * 0.2); c.scale(1, 0.2); c.arc(0, 0, s * 0.62, 0, 2 * math.pi); c.restore(); c.fill()
    r, g, b = hexc('#f3e3cf'); c.set_source_rgb(r, g, b); c.save(); c.translate(cx, cy - s * 0.2); c.scale(1, 0.2)
    for i in range(5): c.arc(0, 0, s * (0.4 - i * 0.07), 0, 2 * math.pi); c.set_line_width(s * 0.035); c.stroke()
    c.restore()
    if steam:
        c.set_source_rgba(1, 1, 1, 0.45); c.set_line_width(s * 0.05); c.set_line_cap(cairo.LINE_CAP_ROUND)
        for dx in (-0.25, 0, 0.25):
            c.move_to(cx + s * dx, cy - s * 0.38); c.curve_to(cx + s * (dx - 0.12), cy - s * 0.6, cx + s * (dx + 0.12), cy - s * 0.75, cx + s * dx, cy - s * 0.95); c.stroke()

def croissant(c, cx, cy, s):
    for i, col in enumerate(['#c7832f', '#d9993f', '#e8b062', '#d9993f', '#c7832f']):
        r, g, b = hexc(col); c.set_source_rgb(r, g, b); a = (i - 2) * 0.42
        c.save(); c.translate(cx + math.sin(a) * s * 0.55, cy + abs(i - 2) * s * 0.12); c.rotate(a); c.scale(1, 1.25)
        c.arc(0, 0, s * (0.34 - abs(i - 2) * 0.05), 0, 2 * math.pi); c.restore(); c.fill()

def dots(c, seed, col, n=60):
    random.seed(seed); r, g, b = hexc(col)
    for _ in range(n):
        c.set_source_rgba(r, g, b, random.uniform(0.05, 0.18)); c.arc(random.uniform(0, W), random.uniform(0, H), random.uniform(6, 60), 0, 2 * math.pi); c.fill()

def save(name, fn, w=W, h=H):
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, w, h); c = cairo.Context(s); fn(c, w, h); s.write_to_png(os.path.join(OUT, name)); print(name)

def winter(c, w, h):
    grad(c, w, h, [(0, hexc('#2b1a12')), (1, hexc('#7a3f22'))]); dots(c, 1, '#ffffff', 90)
    cup(c, 1380, 560, 330)
    text(c, 'NEW THIS WINTER', 140, 300, 44, '#f5c58a'); text(c, 'Cinnamon', 130, 460, 150); text(c, 'Latte', 130, 610, 150)
    text(c, 'Warm spice, velvet milk, double shot', 140, 700, 46, '#f3e3cf', 'Normal', 'Inter'); text(c, 'AED 18', 140, 860, 96, '#f5c58a')

def breakfast(c, w, h):
    grad(c, w, h, [(0, hexc('#f7e8d4')), (1, hexc('#f1c99b'))]); dots(c, 2, '#c7832f', 50)
    croissant(c, 1400, 560, 260); cup(c, 1000, 640, 170, steam=False)
    text(c, 'Breakfast', 130, 380, 140, '#3b2416'); text(c, 'served till 11 am', 140, 480, 60, '#7a3f22', 'Normal', 'Inter')
    text(c, 'Croissant + coffee', 140, 680, 64, '#3b2416'); text(c, 'AED 22', 140, 790, 90, '#b5651d')

def loyalty(c, w, h):
    grad(c, w, h, [(0, hexc('#0f3d3e')), (1, hexc('#1f7a6d'))]); dots(c, 3, '#ffffff', 70)
    r, g, b = hexc('#0b2526'); c.set_source_rgb(r, g, b)
    x, y, pw, ph = 1250, 170, 380, 760
    c.new_path(); rad = 50; c.arc(x + pw - rad, y + rad, rad, -math.pi / 2, 0); c.arc(x + pw - rad, y + ph - rad, rad, 0, math.pi / 2); c.arc(x + rad, y + ph - rad, rad, math.pi / 2, math.pi); c.arc(x + rad, y + rad, rad, math.pi, 1.5 * math.pi); c.close_path(); c.fill()
    r, g, b = hexc('#f5c58a'); c.set_source_rgb(r, g, b)
    for i in range(10):
        cx, cy = x + 85 + (i % 3) * 105, y + 200 + (i // 3) * 115
        c.arc(cx, cy, 38, 0, 2 * math.pi); c.fill() if i < 7 else (c.set_line_width(5), c.stroke(), c.set_source_rgb(r, g, b))
    text(c, 'Lumen Rewards', x + 60, y + 110, 40, '#ffffff')
    text(c, 'Your 10th', 130, 420, 130); text(c, 'coffee is on us', 130, 560, 110, '#f5c58a')
    text(c, 'Scan the code at the counter to join', 140, 680, 48, '#d7efe9', 'Normal', 'Inter')

def beans(c, w, h):
    grad(c, w, h, [(0, hexc('#1a1410')), (1, hexc('#3d2b1f'))])
    random.seed(4)
    for _ in range(140):
        x, y, a = random.uniform(0, w), random.uniform(0, h), random.uniform(0, 3.14)
        c.save(); c.translate(x, y); c.rotate(a); c.scale(1, 0.68); r, g, b = hexc(random.choice(['#4a2c1a', '#5e3820', '#3a2214'])); c.set_source_rgb(r, g, b); c.arc(0, 0, 34, 0, 2 * math.pi); c.fill()
        c.set_source_rgba(0, 0, 0, 0.35); c.set_line_width(5); c.move_to(-26, 0); c.curve_to(-8, -10, 8, 10, 26, 0); c.stroke(); c.restore()

def welcome(c, w, h):
    grad(c, w, h, [(0, hexc('#14213d')), (1, hexc('#3a5a98'))]); dots(c, 5, '#ffffff', 60)
    text(c, 'Welcome to', 140, 380, 70, '#c9d6f2', 'Normal', 'Inter'); text(c, 'Lumen Coffee', 130, 540, 150)
    text(c, 'Head office · Visitors please sign in at reception', 140, 650, 46, '#c9d6f2', 'Normal', 'Inter')

def staff(c, w, h):
    grad(c, w, h, [(0, hexc('#2d1e4a')), (1, hexc('#6a3fa0'))]); dots(c, 6, '#ffffff', 50)
    text(c, 'TEAM NEWS', 140, 300, 44, '#e2c7ff'); text(c, 'Barista of', 130, 450, 120); text(c, 'the month', 130, 580, 120)
    text(c, 'Congratulations Sara · Marina branch', 140, 690, 50, '#e2c7ff', 'Normal', 'Inter')
    cup(c, 1450, 560, 260, body='#ffffff')

def smoothie(c, w, h):
    grad(c, w, h, [(0, hexc('#ff8a5b')), (1, hexc('#ffcf5b'))]); dots(c, 7, '#ffffff', 60)
    r, g, b = hexc('#ffffff'); c.set_source_rgba(r, g, b, 0.9)
    c.move_to(1250, 250); c.line_to(1600, 250); c.line_to(1550, 900); c.line_to(1300, 900); c.close_path(); c.fill()
    r, g, b = hexc('#ff5d73'); c.set_source_rgb(r, g, b); c.move_to(1262, 330); c.line_to(1588, 330); c.line_to(1545, 880); c.line_to(1305, 880); c.close_path(); c.fill()
    text(c, 'Cool down', 130, 420, 140, '#3a1d10'); text(c, 'Berry smoothie', 140, 540, 70, '#3a1d10'); text(c, 'AED 20', 140, 700, 100, '#ffffff')

def menu_portrait(c, w, h):
    grad(c, w, h, [(0, hexc('#1b120c')), (1, hexc('#3b2416'))], 1.2)
    text(c, 'LUMEN', 90, 180, 110, '#f5c58a'); text(c, 'COFFEE MENU', 95, 250, 46, '#f3e3cf', 'Normal', 'Inter')
    items = [('Espresso', '12'), ('Flat white', '16'), ('Cappuccino', '16'), ('Cinnamon latte', '18'), ('Iced mocha', '19'), ('Berry smoothie', '20'), ('Croissant', '10'), ('Cheese toast', '14')]
    for i, (n, p) in enumerate(items):
        y = 420 + i * 150; text(c, n, 95, y, 60, '#ffffff'); text(c, 'AED ' + p, 760, y, 56, '#f5c58a')
        c.set_source_rgba(1, 1, 1, 0.12); c.rectangle(95, y + 40, 890, 2); c.fill()
    cup(c, 540, 1700, 150)

def logo(c, w, h):
    c.set_source_rgba(0, 0, 0, 0); c.paint()
    r, g, b = hexc('#3b2416'); c.set_source_rgb(r, g, b); c.arc(256, 256, 240, 0, 2 * math.pi); c.fill()
    cup(c, 256, 270, 120); text(c, 'LUMEN', 128, 450, 58, '#f5c58a')

save('cinnamon-latte.png', winter); save('breakfast-deal.png', breakfast); save('lumen-rewards.png', loyalty); save('coffee-beans.png', beans)
save('welcome-head-office.png', welcome); save('barista-of-the-month.png', staff); save('berry-smoothie.png', smoothie)
save('menu-board-portrait.png', menu_portrait, 1080, 1920)
s = cairo.ImageSurface(cairo.FORMAT_ARGB32, 512, 512); logo(cairo.Context(s), 512, 512); s.write_to_png(os.path.join(OUT, 'lumen-logo.png')); print('lumen-logo.png')
