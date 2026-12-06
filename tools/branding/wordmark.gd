extends SceneTree
# Prints the outlines of the wordmark as SVG path data (JSON), for the logo SVGs.
#   godot --headless --script wordmark.gd -- <font file> <weight> <opsz> <word> [<word> ...]
# The words are shaped as one string (so kerning between them stays) and returned as one path per word.
# Coordinates are in units of a font size of 100, baseline at y = 0, y down.

const SIZE := 1000          # outlines are read at a large size and scaled down, without hinting

func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 4:
		printerr("usage: -- <font> <wght> <opsz> <word> [<word> ...]")
		quit(2)
		return
	var font := FontFile.new()
	if font.load_dynamic_font(args[0]) != OK:
		printerr("cannot load font ", args[0])
		quit(2)
		return
	font.hinting = TextServer.HINTING_NONE
	font.subpixel_positioning = TextServer.SUBPIXEL_POSITIONING_DISABLED
	var ts := TextServerManager.get_primary_interface()
	var axes := ts.font_supported_variation_list(font.get_rids()[0])
	var wanted := {ts.name_to_tag("wght"): float(args[1]), ts.name_to_tag("opsz"): float(args[2])}
	var coords := {}
	for tag in wanted:
		if axes.has(tag):
			coords[tag] = wanted[tag]
	var variation := FontVariation.new()
	variation.base_font = font
	variation.variation_opentype = coords

	var words := args.slice(3)
	var text := "".join(words)
	var line := TextLine.new()
	line.add_string(text, variation, SIZE)
	var glyphs: Array = ts.shaped_text_get_glyphs(line.get_rid())

	var paths: Array[String] = []
	var ends: Array[int] = []
	var total := 0
	for word in words:
		total += word.length()
		ends.append(total)
		paths.append("")
	var pen := 0.0
	var scale := 100.0 / SIZE
	var left := INF
	var right := -INF
	var top := INF
	var bottom := -INF
	for glyph in glyphs:
		var word_index := 0
		while glyph["start"] >= ends[word_index]:
			word_index += 1
		var origin: Vector2 = Vector2(pen, 0.0) + glyph["offset"]
		var outline: Dictionary = ts.font_get_glyph_contours(glyph["font_rid"], SIZE, glyph["index"])
		var points: PackedVector3Array = outline["points"]
		var contour_ends: PackedInt32Array = outline["contours"]
		var first := 0
		for last in contour_ends:
			var contour: Array = []
			for i in range(first, last + 1):
				var p := Vector2(points[i].x + origin.x, points[i].y + origin.y) * scale
				contour.append([p, int(points[i].z)])
				left = min(left, p.x)
				right = max(right, p.x)
				top = min(top, p.y)
				bottom = max(bottom, p.y)
			paths[word_index] += _path(contour)
			first = last + 1
		pen += glyph["advance"]

	var out := {"axes": coords.size(), "paths": paths, "left": left, "right": right, "top": top, "bottom": bottom}
	print("WORDMARK ", JSON.stringify(out))
	quit(0)

func _n(v: float) -> String:
	var s := "%.3f" % v
	s = s.rstrip("0").rstrip(".")
	return "0" if s == "-0" else s

func _p(p: Vector2) -> String:
	return _n(p.x) + "," + _n(p.y)

# One closed contour as SVG: quadratic (TrueType, with implied on-curve points) or cubic (CFF) segments.
func _path(contour: Array) -> String:
	var count := contour.size()
	var start_index := -1
	for i in count:
		if contour[i][1] == TextServer.CONTOUR_CURVE_TAG_ON:
			start_index = i
			break
	var ordered: Array = []
	var start: Vector2
	if start_index < 0:
		start = (contour[0][0] + contour[count - 1][0]) * 0.5
		ordered = contour.duplicate()
	else:
		start = contour[start_index][0]
		for i in range(1, count):
			ordered.append(contour[(start_index + i) % count])
	var d := "M" + _p(start)
	var i := 0
	while i < ordered.size():
		var point: Vector2 = ordered[i][0]
		var tag: int = ordered[i][1]
		if tag == TextServer.CONTOUR_CURVE_TAG_ON:
			d += "L" + _p(point)
			i += 1
		elif tag == TextServer.CONTOUR_CURVE_TAG_OFF_CONIC:
			var next: Array = ordered[i + 1] if i + 1 < ordered.size() else [start, TextServer.CONTOUR_CURVE_TAG_ON]
			if next[1] == TextServer.CONTOUR_CURVE_TAG_ON:
				d += "Q" + _p(point) + " " + _p(next[0])
				i += 2
			else:
				d += "Q" + _p(point) + " " + _p((point + next[0]) * 0.5)
				i += 1
		else:
			var second: Vector2 = ordered[i + 1][0]
			var end: Vector2 = ordered[i + 2][0] if i + 2 < ordered.size() else start
			d += "C" + _p(point) + " " + _p(second) + " " + _p(end)
			i += 3
	return d + "Z"
