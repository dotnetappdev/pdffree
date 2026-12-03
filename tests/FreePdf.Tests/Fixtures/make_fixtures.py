#!/usr/bin/env python3
"""Regenerates the PDF fixtures used by FixtureTests.

The fixtures are committed, so this only needs to run when one is added or changed:

    pip install fonttools pypdf pillow
    python3 make_fixtures.py

Every file is built byte by byte here (pypdf is only used to encrypt), so each one exercises
exactly the PDF feature its name describes. The test fonts contain a single glyph, "A", drawn as
a solid square from (100,100) to (900,900) in a 1000-unit em. No real font looks like that, so a
test can tell from the pixels whether the embedded program was really used.
"""

import io
import os
import zlib

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.t2CharStringPen import T2CharStringPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

HERE = os.path.dirname(os.path.abspath(__file__))


# --- A minimal PDF writer --------------------------------------------------------------------

def stream(dictionary, data):
    return b"<<" + dictionary + b" /Length %d>>\nstream\n" % len(data) + data + b"\nendstream"


def build(objects, trailer_extra=b"", corrupt_xref=False):
    """objects[i] is the body of object i+1; object 1 must be the catalog."""
    out = bytearray(b"%PDF-1.7\n%\xe2\xe3\xcf\xd3\n")
    offsets = []
    for number, body in enumerate(objects, start=1):
        offsets.append(len(out))
        out += b"%d 0 obj\n" % number + body + b"\nendobj\n"
    xref = len(out)
    out += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objects) + 1)
    for offset in offsets:
        out += b"%010d 00000 n \n" % (offset + 7 if corrupt_xref else offset)
    out += b"trailer\n<</Size %d /Root 1 0 R%s>>\nstartxref\n%d\n%%%%EOF\n" % (len(objects) + 1, trailer_extra, xref)
    return bytes(out)


def page_doc(content, resources=b"", page_extra=b"", size=(200, 200), extra_objects=()):
    """Catalog, Pages, one Page and its content stream are objects 1-4; extras start at 5."""
    objects = [
        b"<</Type /Catalog /Pages 2 0 R>>",
        b"<</Type /Pages /Kids [3 0 R] /Count 1>>",
        b"<</Type /Page /Parent 2 0 R /MediaBox [0 0 %d %d] /Contents 4 0 R /Resources <<%s>>%s>>"
        % (size[0], size[1], resources, page_extra),
        stream(b"", content),
    ]
    objects.extend(extra_objects)
    return build(objects)


def write(name, data):
    with open(os.path.join(HERE, name), "wb") as f:
        f.write(data)


# --- Test fonts ------------------------------------------------------------------------------

def draw_square(pen):
    pen.moveTo((100, 100))
    pen.lineTo((100, 900))
    pen.lineTo((900, 900))
    pen.lineTo((900, 100))
    pen.closePath()


def make_truetype():
    fb = FontBuilder(1000, isTTF=True)
    fb.setupGlyphOrder([".notdef", "A"])
    fb.setupCharacterMap({0x41: "A"})
    pen = TTGlyphPen(None)
    draw_square(pen)
    fb.setupGlyf({".notdef": TTGlyphPen(None).glyph(), "A": pen.glyph()})
    fb.setupHorizontalMetrics({".notdef": (1000, 0), "A": (1000, 100)})
    fb.setupHorizontalHeader(ascent=1000, descent=0)
    fb.setupNameTable({"familyName": "FreePdfTestSquare", "styleName": "Regular"})
    fb.setupOS2()
    fb.setupPost()
    data = io.BytesIO()
    fb.save(data)
    return data.getvalue()


def make_cff():
    fb = FontBuilder(1000, isTTF=False)
    fb.setupGlyphOrder([".notdef", "A"])
    fb.setupCharacterMap({0x41: "A"})
    notdef = T2CharStringPen(1000, None)
    square = T2CharStringPen(1000, None)
    draw_square(square)
    fb.setupCFF("FreePdfTestSquare", {"FullName": "FreePdfTestSquare"},
                {".notdef": notdef.getCharString(), "A": square.getCharString()}, {})
    fb.setupHorizontalMetrics({".notdef": (1000, 0), "A": (1000, 100)})
    fb.setupHorizontalHeader(ascent=1000, descent=0)
    fb.setupNameTable({"familyName": "FreePdfTestSquare", "styleName": "Regular"})
    fb.setupOS2()
    fb.setupPost()
    data = io.BytesIO()
    fb.save(data)
    data.seek(0)
    return TTFont(data).reader["CFF "]  # the bare CFF table, as FontFile3 /Type1C wants


def t1_number(v):
    if -107 <= v <= 107:
        return bytes([v + 139])
    if 108 <= v <= 1131:
        v -= 108
        return bytes([(v >> 8) + 247, v & 0xFF])
    if -1131 <= v <= -108:
        v = -v - 108
        return bytes([(v >> 8) + 251, v & 0xFF])
    return b"\xff" + v.to_bytes(4, "big", signed=True)


def t1_encrypt(data, r, skip):
    out = bytearray()
    for p in bytes(skip) + data:
        c = p ^ (r >> 8)
        r = ((c + r) * 52845 + 22719) & 0xFFFF
        out.append(c)
    return bytes(out)


def make_type1():
    def charstring(*ops):
        program = b""
        for op in ops:
            program += t1_number(op) if isinstance(op, int) else op
        return t1_encrypt(program, 4330, 4)

    hsbw, rmoveto, rlineto, closepath, endchar = b"\x0d", b"\x15", b"\x05", b"\x09", b"\x0e"
    notdef = charstring(0, 1000, hsbw, endchar)
    square = charstring(0, 1000, hsbw, 100, 100, rmoveto, 0, 800, rlineto, 800, 0, rlineto,
                        0, -800, rlineto, closepath, endchar)

    clear = (b"%!PS-AdobeFont-1.0: FreePdfTestSquare 001.000\n"
             b"12 dict begin\n/FontName /FreePdfTestSquare def\n/FontType 1 def\n/PaintType 0 def\n"
             b"/FontMatrix [0.001 0 0 0.001 0 0] readonly def\n/FontBBox {0 0 1000 1000} readonly def\n"
             b"/Encoding StandardEncoding def\ncurrentdict end\ncurrentfile eexec\n")
    private = (b"dup /Private 8 dict dup begin\n"
               b"/RD{string currentfile exch readstring pop}executeonly def\n"
               b"/ND{noaccess def}executeonly def\n/NP{noaccess put}executeonly def\n"
               b"/lenIV 4 def\n/password 5839 def\n/MinFeature {16 16} def\n/BlueValues [] def\n"
               b"/Subrs 0 array\nND\n2 index /CharStrings 2 dict dup begin\n"
               b"/.notdef %d RD " % len(notdef) + notdef + b" ND\n"
               b"/A %d RD " % len(square) + square + b" ND\n"
               b"end\nend\nreadonly put\nnoaccess put\ndup /FontName get exch definefont pop\n"
               b"mark currentfile closefile\n")
    encrypted = t1_encrypt(private, 55665, 4)
    trailer = b"0" * 64 + b"\n" + (b"0" * 64 + b"\n") * 7 + b"cleartomark\n"
    return clear, encrypted, trailer


def font_page(font_object, font_file_object):
    """A page drawing "A" at 100pt from (50,50) with the font in object 5, its program in 6."""
    return page_doc(b"BT /F1 100 Tf 50 50 Td (A) Tj ET", resources=b"/Font <</F1 5 0 R>>",
                    extra_objects=[font_object, font_file_object])


def simple_font(subtype, file_key):
    return (b"<</Type /Font /Subtype /%s /BaseFont /FreePdfTestSquare /FirstChar 65 /LastChar 65"
            b" /Widths [1000] /FontDescriptor 7 0 R>>" % subtype, file_key)


def descriptor(file_key):
    return (b"<</Type /FontDescriptor /FontName /FreePdfTestSquare /Flags 32 /FontBBox [0 0 1000 1000]"
            b" /ItalicAngle 0 /Ascent 1000 /Descent 0 /CapHeight 900 /StemV 80 /%s 6 0 R>>" % file_key)


def font_fixtures():
    ttf = make_truetype()
    font, key = simple_font(b"TrueType", b"FontFile2")
    write("font-truetype.pdf", page_doc(
        b"BT /F1 100 Tf 50 50 Td (A) Tj ET", resources=b"/Font <</F1 5 0 R>>",
        extra_objects=[font, stream(b"/Length1 %d" % len(ttf), ttf), descriptor(key)]))

    cff = make_cff()
    font, key = simple_font(b"Type1", b"FontFile3")
    write("font-cff.pdf", page_doc(
        b"BT /F1 100 Tf 50 50 Td (A) Tj ET", resources=b"/Font <</F1 5 0 R>>",
        extra_objects=[font, stream(b"/Subtype /Type1C", cff), descriptor(key)]))

    clear, encrypted, trailer = make_type1()
    font, key = simple_font(b"Type1", b"FontFile")
    write("font-type1.pdf", page_doc(
        b"BT /F1 100 Tf 50 50 Td (A) Tj ET", resources=b"/Font <</F1 5 0 R>>",
        extra_objects=[font,
                       stream(b"/Length1 %d /Length2 %d /Length3 %d" % (len(clear), len(encrypted), len(trailer)),
                              clear + encrypted + trailer),
                       descriptor(key)]))

    # Type0 + CIDFontType2 with Identity-H: the 2-byte code 0001 is glyph 1 ("A"); the
    # ToUnicode map says it is the text "Z" so a test can tell the map was used.
    to_unicode = (b"/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n"
                  b"/CMapName /Test def 1 begincodespacerange <0000> <FFFF> endcodespacerange\n"
                  b"1 beginbfchar <0001> <005A> endbfchar endcmap CMapName currentdict /CMap defineresource pop end end")
    write("font-type0.pdf", page_doc(
        b"BT /F1 100 Tf 50 50 Td <0001> Tj ET", resources=b"/Font <</F1 5 0 R>>",
        extra_objects=[
            b"<</Type /Font /Subtype /Type0 /BaseFont /FreePdfTestSquare /Encoding /Identity-H"
            b" /DescendantFonts [8 0 R] /ToUnicode 9 0 R>>",
            stream(b"/Length1 %d" % len(ttf), ttf),
            descriptor(b"FontFile2"),
            b"<</Type /Font /Subtype /CIDFontType2 /BaseFont /FreePdfTestSquare /CIDToGIDMap /Identity"
            b" /CIDSystemInfo <</Registry (Adobe) /Ordering (Identity) /Supplement 0>>"
            b" /FontDescriptor 7 0 R /DW 1000>>",
            stream(b"", to_unicode),
        ]))


# --- Filters ---------------------------------------------------------------------------------

def ascii85(data):
    out = bytearray()
    for i in range(0, len(data), 4):
        chunk = data[i:i + 4]
        padded = chunk + b"\0" * (4 - len(chunk))
        n = int.from_bytes(padded, "big")
        if n == 0 and len(chunk) == 4:
            out += b"z"
            continue
        digits = []
        for _ in range(5):
            digits.append(n % 85 + 33)
            n //= 85
        out += bytes(reversed(digits))[:len(chunk) + 1]
    return bytes(out) + b"~>"


def run_length(data):
    out = bytearray()
    i = 0
    while i < len(data):
        run = 1
        while i + run < len(data) and run < 128 and data[i + run] == data[i]:
            run += 1
        if run > 1:
            out += bytes([257 - run, data[i]])
            i += run
        else:
            literal = data[i:i + 128]
            out += bytes([len(literal) - 1]) + literal
            i += len(literal)
    return bytes(out) + b"\x80"


def lzw(data):
    """LZW with EarlyChange 1, as /LZWDecode expects by default."""
    table = {bytes([i]): i for i in range(256)}
    next_code, width = 258, 9
    bits, nbits, out = 0, 0, bytearray()

    def emit(code):
        nonlocal bits, nbits
        bits = (bits << width) | code
        nbits += width
        while nbits >= 8:
            nbits -= 8
            out.append((bits >> nbits) & 0xFF)

    emit(256)
    w = b""
    for byte in data:
        wc = w + bytes([byte])
        if wc in table:
            w = wc
            continue
        emit(table[w])
        table[wc] = next_code
        next_code += 1
        if next_code + 1 > (1 << width) and width < 12:
            width += 1
        if next_code >= 4094:
            emit(256)
            table = {bytes([i]): i for i in range(256)}
            next_code, width = 258, 9
        w = bytes([byte])
    if w:
        emit(table[w])
    emit(257)
    if nbits:
        out.append((bits << (8 - nbits)) & 0xFF)
    return bytes(out)


def filter_fixture():
    # Each page fills its whole 100x100 box red, with its content stream encoded differently.
    content = b"1 0 0 rg 0 0 100 100 re f " + b"% padding so runs and repeats occur\n" * 4
    encodings = [
        b"/Filter [/ASCII85Decode /FlateDecode]", ascii85(zlib.compress(content)),
        b"/Filter /ASCIIHexDecode", content.hex().encode() + b">",
        b"/Filter /RunLengthDecode", run_length(content),
        b"/Filter /LZWDecode", lzw(content),
    ]
    pages = len(encodings) // 2
    objects = [b"<</Type /Catalog /Pages 2 0 R>>",
               b"<</Type /Pages /Kids [%s] /Count %d>>" % (b" ".join(b"%d 0 R" % (3 + 2 * i) for i in range(pages)), pages)]
    for i in range(pages):
        objects.append(b"<</Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents %d 0 R>>" % (4 + 2 * i))
        objects.append(stream(encodings[2 * i], encodings[2 * i + 1]))
    write("filters.pdf", build(objects))


# --- File structure --------------------------------------------------------------------------

def png_up(rows, width):
    """Encode rows with the PNG "Up" predictor, as /DecodeParms <</Predictor 12>> expects."""
    out, previous = bytearray(), bytes(width)
    for row in rows:
        out.append(2)
        out += bytes((b - a) & 0xFF for a, b in zip(previous, row))
        previous = row
    return bytes(out)


def object_stream_fixture():
    """PDF 1.5 layout: objects in an object stream, a cross-reference stream, no xref table."""
    compressed = [
        b"<</Type /Catalog /Pages 2 0 R>>",
        b"<</Type /Pages /Kids [3 0 R] /Count 1>>",
        b"<</Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R>>",
    ]
    header, body = b"", b""
    for number, obj in enumerate(compressed, start=1):
        header += b"%d %d " % (number, len(body))
        body += obj + b"\n"
    objstm = zlib.compress(header + body)

    out = bytearray(b"%PDF-1.5\n%\xe2\xe3\xcf\xd3\n")
    content_offset = len(out)
    out += b"4 0 obj\n" + stream(b"", b"0 0 1 rg 0 0 100 100 re f") + b"\nendobj\n"
    objstm_offset = len(out)
    out += (b"5 0 obj\n" + stream(b"/Type /ObjStm /N 3 /First %d /Filter /FlateDecode" % len(header), objstm)
            + b"\nendobj\n")
    xref_offset = len(out)
    # W [1 2 1]: type, offset or object-stream number, generation or index.
    rows = [bytes([0, 0, 0, 255])]
    rows += [bytes([2, 0, 5, i]) for i in range(3)]
    rows += [bytes([1]) + content_offset.to_bytes(2, "big") + b"\0",
             bytes([1]) + objstm_offset.to_bytes(2, "big") + b"\0",
             bytes([1]) + xref_offset.to_bytes(2, "big") + b"\0"]
    data = zlib.compress(png_up(rows, 4))
    out += (b"6 0 obj\n" + stream(b"/Type /XRef /Size 7 /W [1 2 1] /Root 1 0 R /Filter /FlateDecode"
                                  b" /DecodeParms <</Predictor 12 /Columns 4>>", data)
            + b"\nendobj\nstartxref\n%d\n%%%%EOF\n" % xref_offset)
    write("object-streams.pdf", bytes(out))


def broken_xref_fixture():
    """Every xref offset is 7 bytes off, so the reader has to rebuild the table by scanning."""
    write("broken-xref.pdf", build([
        b"<</Type /Catalog /Pages 2 0 R>>",
        b"<</Type /Pages /Kids [3 0 R] /Count 1>>",
        b"<</Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R>>",
        stream(b"", b"0 1 0 rg 0 0 100 100 re f"),
    ], corrupt_xref=True))


# --- Graphics --------------------------------------------------------------------------------

def graphics_fixtures():
    # Axial shading, red on the left to blue on the right.
    write("shading-axial.pdf", page_doc(
        b"/Sh0 sh", resources=b"/Shading <</Sh0 5 0 R>>", extra_objects=[
            b"<</ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 200 0] /Extend [true true]"
            b" /Function <</FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1>>>>"]))

    # A 2x1 Indexed image (palette: green, yellow) stretched over the page.
    write("image-indexed.pdf", page_doc(
        b"q 200 0 0 200 0 0 cm /Im0 Do Q", resources=b"/XObject <</Im0 5 0 R>>", extra_objects=[
            stream(b"/Type /XObject /Subtype /Image /Width 2 /Height 1 /BitsPerComponent 8"
                   b" /ColorSpace [/Indexed /DeviceRGB 1 <00FF00FFFF00>]", b"\x00\x01")]))

    # A JPEG (DCTDecode) image: left half blue, right half white.
    from PIL import Image
    image = Image.new("RGB", (64, 32), (255, 255, 255))
    image.paste((0, 0, 255), (0, 0, 32, 32))
    jpeg = io.BytesIO()
    image.save(jpeg, "JPEG", quality=95)
    write("image-jpeg.pdf", page_doc(
        b"q 200 0 0 100 0 50 cm /Im0 Do Q", resources=b"/XObject <</Im0 5 0 R>>", extra_objects=[
            stream(b"/Type /XObject /Subtype /Image /Width 64 /Height 32 /BitsPerComponent 8"
                   b" /ColorSpace /DeviceRGB /Filter /DCTDecode", jpeg.getvalue())]))

    # A page rotated 90 degrees: a 200x100 MediaBox with a red square at the left end.
    write("rotated.pdf", page_doc(b"1 0 0 rg 0 0 50 100 re f", page_extra=b" /Rotate 90", size=(200, 100)))

    # An annotation drawn only through its appearance stream.
    write("annotation.pdf", page_doc(
        b"", page_extra=b" /Annots [5 0 R]", extra_objects=[
            b"<</Type /Annot /Subtype /Square /Rect [50 50 150 150] /F 4 /AP <</N 6 0 R>>>>",
            stream(b"/Type /XObject /Subtype /Form /BBox [0 0 100 100]", b"0 0.5 0 rg 0 0 100 100 re f")]))

    # A transparency group painted at 50% alpha whose content resets alpha to 1 internally.
    write("transparency-group.pdf", page_doc(
        b"/G0 gs /X0 Do", resources=b"/ExtGState <</G0 5 0 R>> /XObject <</X0 6 0 R>>", extra_objects=[
            b"<</Type /ExtGState /ca 0.5>>",
            stream(b"/Type /XObject /Subtype /Form /BBox [0 0 200 200] /Group <</S /Transparency>>"
                   b" /Resources <</ExtGState <</G1 7 0 R>>>>", b"/G1 gs 0 0 0 rg 0 0 200 200 re f"),
            b"<</Type /ExtGState /ca 1>>"]))

    # A tiling pattern: 20x20 cells with a 10x10 black square in the lower-left corner.
    write("pattern-tiling.pdf", page_doc(
        b"/Pattern cs /P0 scn 0 0 200 200 re f", resources=b"/Pattern <</P0 5 0 R>>", extra_objects=[
            stream(b"/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 20 20]"
                   b" /XStep 20 /YStep 20 /Resources <<>>", b"0 0 0 rg 0 0 10 10 re f")]))


# --- Encryption ------------------------------------------------------------------------------

def encrypted_fixtures():
    from pypdf import PdfReader, PdfWriter

    plain = page_doc(b"1 0 0 rg 0 0 100 100 re f BT /F1 12 Tf 10 150 Td (Secret text) Tj ET",
                     resources=b"/Font <</F1 5 0 R>>",
                     extra_objects=[b"<</Type /Font /Subtype /Type1 /BaseFont /Helvetica>>"])
    for algorithm, name in [("RC4-40", "rc4-40"), ("RC4-128", "rc4-128"), ("AES-128", "aes-128"),
                            ("AES-256-R5", "aes-256-r5"), ("AES-256", "aes-256")]:
        writer = PdfWriter(clone_from=PdfReader(io.BytesIO(plain)))
        writer.encrypt(user_password="user", owner_password="owner", algorithm=algorithm)
        out = io.BytesIO()
        writer.write(out)
        write("encrypted-%s.pdf" % name, out.getvalue())

    writer = PdfWriter(clone_from=PdfReader(io.BytesIO(plain)))
    writer.encrypt(user_password="", owner_password="owner", algorithm="AES-128")
    out = io.BytesIO()
    writer.write(out)
    write("encrypted-no-user-password.pdf", out.getvalue())


if __name__ == "__main__":
    font_fixtures()
    filter_fixture()
    object_stream_fixture()
    broken_xref_fixture()
    graphics_fixtures()
    encrypted_fixtures()
