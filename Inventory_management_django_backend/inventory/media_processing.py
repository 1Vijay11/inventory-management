"""
K2: making uploaded files small (and private), ALWAYS on the server.

  Product photo  → full size: max 1600 px, WebP quality 80   (~120–250 KB)
                 → thumbnail: max 400 px,  WebP quality 75   (~15–30 KB, for lists)
  Pattern image  → max 2400 px, WebP quality 85              (stitches stay readable)
  Pattern PDF    → lossless tidy with pikepdf, kept only if smaller (never changes how it looks)

Every image is also turned upright (phones store "rotate me" as a note instead of rotating) and saved WITHOUT its
metadata: the hidden EXIF data in phone photos can include the GPS location where the photo was taken.

Why on the server even though the app will also shrink photos (K3): the server can't trust old app versions or Postman.
Files arrive here AFTER inventory/files.py checked them (real image or PDF, size limits).
"""
import io
import logging

from django.core.files.base import ContentFile
from PIL import Image, ImageOps

from . import limits   # DATA-4: LOGO_MAX_SIDE

logger = logging.getLogger(__name__)

PHOTO_MAX_SIDE = 1600
PHOTO_QUALITY = 80
THUMB_MAX_SIDE = 400
THUMB_QUALITY = 75
PATTERN_IMAGE_MAX_SIDE = 2400
PATTERN_IMAGE_QUALITY = 85
LOGO_QUALITY = 85   # DATA-4 (its size, 512 px, is limits.LOGO_MAX_SIDE)


def process_product_photo(uploaded_file):
    """Returns (full photo, thumbnail) as two new WebP files, ready to save on the product."""
    full = make_webp(uploaded_file, PHOTO_MAX_SIDE, PHOTO_QUALITY)
    thumbnail = make_webp(uploaded_file, THUMB_MAX_SIDE, THUMB_QUALITY)
    return full, thumbnail


def process_logo(uploaded_file):
    """DATA-4: the business logo, max 512 px (it's only ever shown small), quality 85 (a logo has sharp edges and text)."""
    return make_webp(uploaded_file, limits.LOGO_MAX_SIDE, LOGO_QUALITY)


def process_pattern_file(uploaded_file):
    """
    Returns the file to store for a pattern: images become WebP, PDFs get the lossless tidy, and every other
    document (Word, Excel, text...) is stored exactly as uploaded (re-saving those could change how they look).
    files.check_pattern_upload already named the file "upload.<real extension>".
    """
    if uploaded_file.name.endswith(".pdf"):
        return tidy_pdf(uploaded_file)
    if uploaded_file.name.endswith((".jpg", ".png", ".webp")):
        return make_webp(uploaded_file, PATTERN_IMAGE_MAX_SIDE, PATTERN_IMAGE_QUALITY)
    uploaded_file.seek(0)
    return uploaded_file


def make_webp(uploaded_file, max_side, quality):
    """
    Opens an image, turns it upright, shrinks it so neither side is longer than max_side (never makes it bigger),
    and saves it as WebP with NO metadata. Returns a new in-memory file called "upload.webp".
    """
    uploaded_file.seek(0)
    with Image.open(uploaded_file) as original:
        # Step 1: upright. exif_transpose applies the photo's "rotate me" note and drops it.
        try:
            image = ImageOps.exif_transpose(original)
        except Exception:
            image = original.copy()   # a broken EXIF note: just use the picture as it is

        # Step 2: colours WebP can store. Keep transparency if the image has it (e.g. a PNG pattern chart).
        if image.mode in ("RGBA", "LA") or (image.mode == "P" and "transparency" in image.info):
            image = image.convert("RGBA")
        elif image.mode != "RGB":
            image = image.convert("RGB")   # CMYK, greyscale, palette... → normal colour

        # Step 3: shrink (keeps the shape; does nothing if it's already small enough)
        image.thumbnail((max_side, max_side), Image.Resampling.LANCZOS)

        # Step 4: save as WebP. No exif=... argument → no metadata, no GPS. method=6 = slowest, smallest file.
        buffer = io.BytesIO()
        image.save(buffer, format="WEBP", quality=quality, method=6)
    uploaded_file.seek(0)   # so the same upload can be read again (photo → full size, then thumbnail)
    return ContentFile(buffer.getvalue(), name="upload.webp")


def tidy_pdf(uploaded_file):
    """
    Lossless PDF tidy: pikepdf rewrites the file with its internal parts compressed and packed together.
    Pictures and text are NOT changed, so the pattern looks exactly the same. Keeps whichever is smaller.
    If pikepdf can't read the PDF (or isn't installed), the PDF is stored exactly as uploaded.
    """
    uploaded_file.seek(0)
    original_bytes = uploaded_file.read()
    uploaded_file.seek(0)
    try:
        import pikepdf   # imported here: if it's ever missing on a server, uploads still work (just unsqueezed)
        with pikepdf.open(io.BytesIO(original_bytes)) as pdf:
            buffer = io.BytesIO()
            pdf.save(
                buffer,
                compress_streams=True,                                    # compress parts that were stored uncompressed
                object_stream_mode=pikepdf.ObjectStreamMode.generate,     # pack small internal objects together
            )
        tidied_bytes = buffer.getvalue()
    except Exception as error:
        logger.warning(f"PDF tidy skipped, storing as uploaded: {error}")
        tidied_bytes = original_bytes

    if len(tidied_bytes) < len(original_bytes):
        return ContentFile(tidied_bytes, name="upload.pdf")
    return ContentFile(original_bytes, name="upload.pdf")
