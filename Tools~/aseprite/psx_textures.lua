-- LEVANTA, BOI! (Unity) - PSX-style tileable textures, painted procedurally (no photos). CC0, made for this project.
-- usage: Aseprite.exe -b --script-param out=<folder> --script psx_textures.lua
-- Style (PLANO_V4 / REV_ARTE): 64-128 px, nearest filter, soft painted values with 4x4 ordered dither between two tones,
-- no 1 px black outlines (that was the pixel-art look we are leaving), master palette of protoF (A1).
local out = app.params["out"] or "."
local function C(h) return Color{ r=tonumber(h:sub(2,3),16), g=tonumber(h:sub(4,5),16), b=tonumber(h:sub(6,7),16), a=255 } end
local function hx(h) return { tonumber(h:sub(2,3),16), tonumber(h:sub(4,5),16), tonumber(h:sub(6,7),16) } end
local BAYER = { 0,8,2,10, 12,4,14,6, 3,11,1,9, 15,7,13,5 }
local function hash(x, y, s) local n = (x * 374761393 + y * 668265263 + (s or 0) * 2147483647) % 4294967296; n = ((n ~ (n >> 13)) * 1274126177) % 4294967296; return ((n ~ (n >> 16)) % 65536) / 65535 end
local function vnoise(x, y, f, W, H, s) -- tileable value noise (period W/f, H/f)
  local fx, fy = x * f / W, y * f / H; local x0, y0 = math.floor(fx), math.floor(fy); local tx, ty = fx - x0, fy - y0
  tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty)
  local function g(i, j) return hash(i % f, j % f, s) end
  local a = g(x0, y0) + (g(x0 + 1, y0) - g(x0, y0)) * tx; local b = g(x0, y0 + 1) + (g(x0 + 1, y0 + 1) - g(x0, y0 + 1)) * tx
  return a + (b - a) * ty
end
local function mix(a, b, t) return { a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t } end
local function new(W, H) local s = Sprite(W, H, ColorMode.RGB); return s, s.cels[1].image end
local function put(img, x, y, c, W, H) img:drawPixel(x % W, y % H, Color{ r = math.floor(c[1] + 0.5), g = math.floor(c[2] + 0.5), b = math.floor(c[3] + 0.5), a = 255 }) end
-- dithered 2-tone pick: t in 0..1 between colours a and b
local function dith(x, y, t) return t * 16 > BAYER[(y % 4) * 4 + (x % 4) + 1] + 0.5 end
local function paint(img, W, H, fn) for y = 0, H - 1 do for x = 0, W - 1 do put(img, x, y, fn(x, y), W, H) end end end
local function save(s, name) s:saveAs(out .. "/" .. name .. ".png"); s:close() end

-- 1) chita (128x64): encarnado cotton, big 5-petal flowers (white/ouro/rosa/azul) with green leaves, soft shading
do
  local W, H = 128, 64; local s, img = new(W, H)
  local bg, bgD = hx("#C21E3A"), hx("#8E1B2C")
  paint(img, W, H, function(x, y) local n = vnoise(x, y, 8, W, H, 1); return dith(x, y, n * 0.5) and bgD or bg end)
  local flowers = { {16,14,"#F1E6CC","#D9C4A3"}, {58,44,"#F2B822","#C88A10"}, {98,14,"#E8409A","#B02A70"}, {124,50,"#F1E6CC","#BCC8D8"}, {38,58,"#2457D6","#163E9E"}, {80,30,"#F1E6CC","#D9C4A3"} }
  for _, f in ipairs(flowers) do
    local cx, cy, pc, ps = f[1], f[2], hx(f[3]), hx(f[4])
    for k = 0, 1 do local dx = (k == 0) and 1 or -1; for i = 0, 7 do local lx, ly = cx + dx * (6 + i), cy + 6 + math.floor(i / 3); put(img, lx, ly, hx("#138A4A"), W, H); put(img, lx, ly + 1, hx("#0B5A30"), W, H) end end
    for p = 0, 4 do
      local a = p / 5 * 2 * math.pi - math.pi / 2; local px, py = cx + math.cos(a) * 5, cy + math.sin(a) * 5
      for j = -4, 4 do for i = -4, 4 do local d = (i * i + j * j) ^ 0.5; if d <= 3.6 then local sh = (i + j) / 8 + 0.5; put(img, math.floor(px + i), math.floor(py + j), dith(math.floor(px + i), math.floor(py + j), sh * 0.8) and ps or pc, W, H) end end end
    end
    for j = -2, 2 do for i = -2, 2 do if i * i + j * j <= 5 then put(img, cx + i, cy + j, (i + j < 0) and hx("#FFE58A") or hx("#FF7A1A"), W, H) end end end
  end
  save(s, "T_Chita")
end

-- 2) veludo bordado (64x64): anil-noite velvet (soft sheen), gold scrolls and sequins
do
  local W, H = 64, 64; local s, img = new(W, H)
  local a, b = hx("#0E1450"), hx("#1A2470")
  paint(img, W, H, function(x, y) local n = vnoise(x, y, 4, W, H, 2) * 0.7 + 0.3 * math.abs(math.sin((x + y) / W * math.pi * 2)); return dith(x, y, n) and b or a end)
  local gold, goldS, goldL = hx("#F2B822"), hx("#8A5A00"), hx("#FFE58A")
  for y = 0, H - 1 do for x = 0, W - 1 do -- diamond lattice of gold cord (losangos), 2 px cord with shadow side
    local u, v = (x + y) % 32, (x - y + 64) % 32
    if u == 0 or v == 0 then put(img, x, y, gold, W, H) elseif u == 1 or v == 1 then put(img, x, y, goldS, W, H) end
  end end
  for j = 0, 1 do for i = 0, 1 do local cx, cy = i * 32 + 16 * j, j * 32 + 16 - 16 * j -- 4-petal flower in each diamond centre
    for _, d in ipairs({ {0,-3}, {3,0}, {0,3}, {-3,0} }) do for q = -1, 1 do for r = -1, 1 do if q * q + r * r <= 1 then put(img, cx + d[1] + q, cy + d[2] + r, (d[2] < 0 or d[1] < 0) and goldL or gold, W, H) end end end end
    put(img, cx, cy, hx("#C21E3A"), W, H) end end
  for i = 0, 3 do local x, y = (i % 2) * 32, math.floor(i / 2) * 32; for j = -1, 1 do for q = -1, 1 do if q * q + j * j <= 1 then put(img, x + q, y + j, goldL, W, H) end end end; put(img, x + 1, y + 1, goldS, W, H) end
  for i = 0, 23 do local x, y = math.floor(hash(i, 1, 9) * W), math.floor(hash(i, 2, 9) * H); put(img, x, y, hx("#E8F7FF"), W, H) end
  save(s, "T_VeludoBordado")
end

-- 3) palha (64x64): woven straw, 8 px weave, warm values
do
  local W, H = 64, 64; local s, img = new(W, H)
  local l, m, d = hx("#F1E6CC"), hx("#D9C4A3"), hx("#B79F86")
  paint(img, W, H, function(x, y)
    local cx, cy = math.floor(x / 8), math.floor(y / 8); local over = (cx + cy) % 2 == 0
    local u = over and (x % 8) / 7 or (y % 8) / 7; local edge = over and (y % 8) or (x % 8)
    local c = mix(l, m, math.abs(u - 0.5) * 2); if edge == 0 or edge == 7 then c = d elseif dith(x, y, vnoise(x, y, 16, W, H, 3) * 0.35) then c = m end
    return c end)
  save(s, "T_Palha")
end

-- 4) pedra portuguesa (128x128): black-and-white waves (calcadao), stones of ~4 px with grout
do
  local W, H = 128, 128; local s, img = new(W, H)
  local w1, w2, k1, k2, gr = hx("#E6DCC8"), hx("#CFC2AA"), hx("#2E2A44"), hx("#4A4778"), hx("#8F7A6E")
  paint(img, W, H, function(x, y)
    local band = math.sin((x / W) * 2 * math.pi * 2) * 10 + (y % 64); local dark = (band % 64) < 22
    local sx, sy = math.floor((x + (math.floor(y / 4) % 2) * 2) / 4), math.floor(y / 4)
    local gx, gy = (x + (math.floor(y / 4) % 2) * 2) % 4, y % 4
    if gx == 3 or gy == 3 then return gr end
    local t = hash(sx, sy, 4); if dark then return t > 0.5 and k1 or k2 else return t > 0.5 and w1 or w2 end end)
  save(s, "T_PedraPortuguesa")
end

-- 5) reboco (64x64): lime plaster DETAIL in greys around 0.85 (multiply over the role colour), stains low on the wall
do
  local W, H = 64, 64; local s, img = new(W, H)
  local a, b, c = { 236, 236, 236 }, { 214, 214, 214 }, { 190, 190, 190 }
  paint(img, W, H, function(x, y)
    local n = vnoise(x, y, 4, W, H, 5) * 0.6 + vnoise(x, y, 16, W, H, 6) * 0.4; local st = vnoise(x, y, 2, W, H, 12) ^ 3 * 0.5
    if dith(x, y, n * 0.6 + st) then return (n + st > 0.95) and c or b end; return a end)
  save(s, "T_RebocoDetail")
end

-- 6) telha (64x64): canal clay tiles, 4 rows, light top / shadow bottom of each course
do
  local W, H = 64, 64; local s, img = new(W, H)
  local t0, t1, t2 = hx("#C26A44"), hx("#8E4436"), hx("#5C2A24")
  paint(img, W, H, function(x, y)
    local row = math.floor(y / 16); local off = (row % 2) * 8; local u = ((x + off) % 16) / 15; local v = (y % 16) / 15
    local curve = math.sin(u * math.pi); local t = 1 - curve * 0.8 + v * 0.5
    if v > 0.86 then return t2 end
    local n = vnoise(x, y, 8, W, H, 7) * 0.3
    return dith(x, y, math.min(1, t * 0.6 + n)) and t1 or t0 end)
  save(s, "T_Telha")
end

-- 7) fitas (64x16): the 6 ribbon colours in fixed order (A1 §4.1) with a satin highlight row
do
  local W, H = 64, 16; local s, img = new(W, H)
  local F = { "#C21E3A", "#F2B822", "#138A4A", "#2457D6", "#E8409A", "#F1E6CC" }
  paint(img, W, H, function(x, y) local c = hx(F[math.floor(x / (W / 6)) % 6 + 1]); local hl = (y == 3 or y == 4); local sh = y > 12
    if hl then return mix(c, { 255, 255, 255 }, 0.35) elseif sh and dith(x, y, (y - 12) / 4) then return mix(c, { 0, 0, 0 }, 0.3) end; return c end)
  save(s, "T_Fitas")
end

-- 8) espelhos do chapeu (64x64): gold field, diamond mirrors (cool light) and sequin rows - the "cathedral" front
do
  local W, H = 64, 64; local s, img = new(W, H)
  local g, gS, gL, mi, miS = hx("#F2B822"), hx("#8A5A00"), hx("#FFE58A"), hx("#E8F7FF"), hx("#6FA8FF")
  paint(img, W, H, function(x, y) local n = vnoise(x, y, 8, W, H, 8); return dith(x, y, n * 0.5) and gS or g end)
  for j = 0, 1 do for i = 0, 1 do
    local cx, cy = 16 + i * 32, 16 + j * 32
    for yy = -9, 9 do for xx = -9, 9 do local d = math.abs(xx) + math.abs(yy)
      if d <= 7 then put(img, cx + xx, cy + yy, (xx + yy < -2) and mi or ((xx + yy > 4) and miS or mix(mi, miS, 0.4)), W, H)
      elseif d <= 9 then put(img, cx + xx, cy + yy, (yy < 0) and gL or gS, W, H) end end end
  end end
  for i = 0, 15 do local x = i * 4 + 2; put(img, x, 0, gL, W, H); put(img, x, 32, gL, W, H); put(img, 0, x, gL, W, H); put(img, 32, x, gL, W, H) end
  save(s, "T_EspelhosChapeu")
end

-- 9) saia florida (64x64): azul skirt with small white/rosa flowers (pastoras / Kel)
do
  local W, H = 64, 64; local s, img = new(W, H)
  local a, b = hx("#2457D6"), hx("#163E9E")
  paint(img, W, H, function(x, y) return dith(x, y, vnoise(x, y, 4, W, H, 10) * 0.45) and b or a end)
  for i = 0, 11 do local cx, cy = (i % 4) * 16 + ((math.floor(i / 4) % 2) * 8) + 4, math.floor(i / 4) * 21 + 6
    local pc = (i % 3 == 0) and hx("#F0506A") or hx("#F1E6CC")
    for _, d in ipairs({ {0,-2}, {2,0}, {0,2}, {-2,0} }) do for q = 0, 1 do for r = 0, 1 do put(img, cx + d[1] + q - (d[1] < 0 and 1 or 0), cy + d[2] + r - (d[2] < 0 and 1 or 0), pc, W, H) end end end
    put(img, cx, cy, hx("#F2B822"), W, H); put(img, cx + 3, cy + 3, hx("#138A4A"), W, H); put(img, cx + 4, cy + 3, hx("#138A4A"), W, H) end
  save(s, "T_SaiaFlorida")
end

-- 10) madeira pintada (64x64): planked door/shutter detail in greys (multiply over the role colour)
do
  local W, H = 64, 64; local s, img = new(W, H)
  paint(img, W, H, function(x, y) local plank = math.floor(x / 8); local u = (x % 8)
    if u == 0 then return { 120, 120, 120 } end
    local grain = vnoise(x * 4, y, 8, W * 4, H, 11 + plank) ; local v = 210 + grain * 30 - (u == 7 and 30 or 0)
    if dith(x, y, (1 - y / H) * 0.15 + grain * 0.2) then v = v - 18 end
    return { v, v, v } end)
  save(s, "T_MadeiraDetail")
end
print("psx_textures: 10 textures written to " .. out)
