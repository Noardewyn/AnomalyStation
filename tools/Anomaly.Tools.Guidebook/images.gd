extends SceneTree
# Scales and saves the guidebook's images (tools/Anomaly.Tools.Guidebook runs it with Godot headless):
#   godot --headless --script images.gd -- <jobs.txt> <results.txt>
# Each job line is "source<TAB>output.png<TAB>max side". The image is scaled down to at most max side on its long side:
# nearest-neighbour when it is pixel art drawn larger (every 2x2 block one colour: halving and doubling it back with
# nearest-neighbour gives the same pixels), smooth (Lanczos) otherwise, as screenshots and photos are. An image with no
# transparency is saved as RGB.
# Sprites and pixel art stay PNG; a screenshot or photo (its PNG is WEBP_FROM bytes or more, it was not scaled as pixel
# art, and it has more than PALETTE colours) is saved instead as lossy WebP at quality WEBP_QUALITY, beside the planned
# name with .webp. Each result line is "output.png<TAB>width<TAB>height<TAB>kept|nearest|smooth<TAB>written file", or
# "output.png<TAB>ERROR<TAB>code" when the source cannot be read or the file written.

const WEBP_FROM = 20000
const WEBP_QUALITY = 0.8
const PALETTE = 256

func _init():
	var args = OS.get_cmdline_user_args()
	var jobs = FileAccess.open(args[0], FileAccess.READ)
	var results = FileAccess.open(args[1], FileAccess.WRITE)
	while not jobs.eof_reached():
		var line = jobs.get_line()
		if line.is_empty():
			continue
		var parts = line.split("\t")
		var img = Image.new()
		var err = img.load(parts[0])
		if err != OK:
			results.store_line("%s\tERROR\t%d" % [parts[1], err])
			continue
		img.clear_mipmaps()
		if img.is_compressed():
			img.decompress()
		img.convert(Image.FORMAT_RGBA8)
		var max_side = int(parts[2])
		var w = img.get_width()
		var h = img.get_height()
		var mode = "kept"
		if max(w, h) > max_side:
			var scale = float(max_side) / max(w, h)
			var tw = max(1, int(round(w * scale)))
			var th = max(1, int(round(h * scale)))
			if _is_blocky(img):
				mode = "nearest"
				img.resize(tw, th, Image.INTERPOLATE_NEAREST)
			else:
				mode = "smooth"
				img.resize(tw, th, Image.INTERPOLATE_LANCZOS)
		if img.detect_alpha() == Image.ALPHA_NONE:
			img.convert(Image.FORMAT_RGB8)
		var file = parts[1]
		var bytes = img.save_png_to_buffer()
		if bytes.size() >= WEBP_FROM and mode != "nearest" and not _few_colours(img):
			file = parts[1].get_basename() + ".webp"
			bytes = img.save_webp_to_buffer(true, WEBP_QUALITY)
		var out = FileAccess.open(file, FileAccess.WRITE)
		if out == null or bytes.is_empty():
			results.store_line("%s\tERROR\t%d" % [parts[1], FileAccess.get_open_error()])
			continue
		out.store_buffer(bytes)
		out.close()
		results.store_line("%s\t%d\t%d\t%s\t%s" % [parts[1], img.get_width(), img.get_height(), mode, file])
	results.close()
	quit()

func _is_blocky(img: Image) -> bool:
	var w = img.get_width()
	var h = img.get_height()
	if w % 2 != 0 or h % 2 != 0:
		return false
	var copy = img.duplicate()
	copy.resize(w / 2, h / 2, Image.INTERPOLATE_NEAREST)
	copy.resize(w, h, Image.INTERPOLATE_NEAREST)
	return copy.get_data() == img.get_data()

# Pixel art has a small palette; a screenshot or photo passes PALETTE colours within its first rows.
func _few_colours(img: Image) -> bool:
	var data = img.get_data()
	var step = 4 if img.get_format() == Image.FORMAT_RGBA8 else 3
	var seen = {}
	var i = 0
	var n = data.size()
	while i < n:
		var c = (data[i] << 16) | (data[i + 1] << 8) | data[i + 2]
		if step == 4:
			c = c | (data[i + 3] << 24)
		seen[c] = true
		if seen.size() > PALETTE:
			return false
		i += step
	return true
