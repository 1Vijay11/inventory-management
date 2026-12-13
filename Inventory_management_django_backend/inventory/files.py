"""
K1: everything about stored files (product photos + pattern files) in one place.

  1. Checking uploads     → check_image_upload, check_pattern_upload  (type + size, BEFORE anything is saved)
  2. Unguessable names    → stored_image_name, stored_pattern_name     (used by upload_to in models.py)
  3. Private addresses    → product_image_address, pattern_file_address (what the API hands out instead of /media/...)
  4. Deleting files       → delete_product_files                        (a deleted row must not leave its file behind)

Why: before K1, files sat at /media/products/<user id>/<sku>/... with their original names: anyone with (or guessing) the
link could open them, including paid patterns. Now the API only hands out /api/files/... addresses, and the download views
in api_views.py check that the file belongs to whoever is asking.
"""
import hashlib
import os
import uuid
import zipfile

from django.db.models import Sum
from PIL import Image, UnidentifiedImageError

# ── Limits (the Terms of Service mention these, so change both together) ──
MAX_IMAGE_BYTES = 15 * 1024 * 1024   # 15 MB: photos and pattern images (K2 shrinks them a lot after this check)
MAX_PDF_BYTES = 25 * 1024 * 1024     # 25 MB: pattern PDFs
MAX_DOCUMENT_BYTES = 25 * 1024 * 1024   # 25 MB: other pattern documents (Word, Excel, text...)
MAX_IMAGE_PIXELS = 60_000_000        # K2: 60 megapixels (a 48 MP phone photo fits). A small file can still claim huge
                                     # dimensions; opening it to shrink would eat the server's memory, so refuse it first.
STORAGE_QUOTA_BYTES = 1024 * 1024 * 1024   # K2: 1 GB per user for photos + thumbnails + pattern files (Terms §5)

# The image formats we accept, and the extension each one is saved with.
# Decided by what's INSIDE the file (Pillow reads it), never by the name the phone gave it.
IMAGE_EXTENSIONS = {
    "JPEG": ".jpg",
    "PNG": ".png",
    "WEBP": ".webp",
}

# Pattern DOCUMENTS (besides PDFs and images) we accept, by extension. Text files have no "signature" inside, so the
# extension is the only way to know what they are; the checks below then make sure the CONTENT really matches it.
# Left out on purpose: .zip and other archives; old .doc/.xls/.ppt and .docm/.xlsm/.pptm (they can hide macros, small
# programs that run when the file is opened); programs; HTML/SVG (a browser can run scripts inside them).
# The app has the same list (Services/Products/UploadRules.cs): change both together.
OFFICE_TYPES = {               # modern Office files: really zip containers with a known main part inside
    ".docx": "word/document.xml",
    ".xlsx": "xl/workbook.xml",
    ".pptx": "ppt/presentation.xml",
}
OPENDOCUMENT_TYPES = {         # OpenDocument (LibreOffice): zip containers with a "mimetype" entry saying what they are
    ".odt": b"application/vnd.oasis.opendocument.text",
    ".ods": b"application/vnd.oasis.opendocument.spreadsheet",
    ".odp": b"application/vnd.oasis.opendocument.presentation",
}
TEXT_TYPES = [".txt", ".md", ".csv"]   # plain text
RTF_TYPE = ".rtf"                      # Rich Text: always starts with {\rtf
RTF_START = b"{\\rtf"                 # the 5 bytes  {  \  r  t  f
ZERO_BYTE = b"\x00"                    # a byte with the value 0 (never in real text)

ALLOWED_PATTERN_TYPES_TEXT = ("PDF, Word (.docx), Excel (.xlsx), PowerPoint (.pptx), OpenDocument (.odt, .ods, .odp), "
                              "RTF, text (.txt, .md, .csv) or an image (JPEG, PNG, WebP)")

# What each stored extension is served as. Anything else (only possible for files uploaded before K1)
# is sent as a plain download, so a browser can never run it as a web page.
CONTENT_TYPES = {
    ".jpg": "image/jpeg",
    ".jpeg": "image/jpeg",
    ".png": "image/png",
    ".webp": "image/webp",
    ".pdf": "application/pdf",
    ".docx": "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    ".xlsx": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    ".pptx": "application/vnd.openxmlformats-officedocument.presentationml.presentation",
    ".odt": "application/vnd.oasis.opendocument.text",
    ".ods": "application/vnd.oasis.opendocument.spreadsheet",
    ".odp": "application/vnd.oasis.opendocument.presentation",
    ".rtf": "application/rtf",
    ".txt": "text/plain; charset=utf-8",
    ".md": "text/markdown; charset=utf-8",
    ".csv": "text/csv; charset=utf-8",
}


# ═══════════════════════════════════════════════════════════════
#  1. Checking uploads
# ═══════════════════════════════════════════════════════════════

def check_image_upload(uploaded_file):
    """
    For product photos. Returns None if the file is fine, or an error message to show the user.
    When it's fine, the file's name is replaced by a plain one with the RIGHT extension (e.g. "upload.png"),
    so nothing from the phone's file name ever reaches the storage.
    """
    if uploaded_file.size > MAX_IMAGE_BYTES:
        return "That photo is too big. The limit is 15 MB."

    image_format = read_image_format(uploaded_file)
    if image_format == "TOO_LARGE":
        return "That photo's dimensions are too large. Please use a smaller photo."
    if image_format not in IMAGE_EXTENSIONS:
        return "That file isn't a photo we can use. Please choose a JPEG, PNG or WebP image."

    uploaded_file.name = "upload" + IMAGE_EXTENSIONS[image_format]
    return None


def check_pattern_upload(uploaded_file):
    """
    For pattern files: a PDF, an image, or one of the documents above. Returns None if fine, or an error message.
    Renames the file the same way as check_image_upload ("upload.pdf", "upload.docx"...).
    """
    # The extension the phone/PC gave the file. Only used for documents (Step 3), and only together with a content check.
    extension = file_extension(uploaded_file.name)

    # Step 1: a PDF? Every real PDF file starts with the 4 characters "%PDF".
    if read_start(uploaded_file, 4) == b"%PDF":
        if uploaded_file.size > MAX_PDF_BYTES:
            return "That PDF is too big. The limit is 25 MB."
        uploaded_file.name = "upload.pdf"
        return None

    # Step 2: an image? (Pillow decides by the content)
    image_format = read_image_format(uploaded_file)
    if image_format == "TOO_LARGE":
        return "That image's dimensions are too large. Please use a smaller image."
    if image_format in IMAGE_EXTENSIONS:
        if uploaded_file.size > MAX_IMAGE_BYTES:
            return "That image is too big. The limit is 15 MB."
        uploaded_file.name = "upload" + IMAGE_EXTENSIONS[image_format]
        return None

    # Step 3: a document? Its extension must be on the list AND its content must match that extension.
    if extension in OFFICE_TYPES or extension in OPENDOCUMENT_TYPES or extension in TEXT_TYPES or extension == RTF_TYPE:
        if uploaded_file.size > MAX_DOCUMENT_BYTES:
            return "That file is too big. The limit is 25 MB."
        error = check_document_content(uploaded_file, extension)
        if error:
            return error
        uploaded_file.name = "upload" + extension
        return None

    return f"That type of file can't be saved. Pattern files can be a {ALLOWED_PATTERN_TYPES_TEXT}."


def check_document_content(uploaded_file, extension):
    """None if the file really is what its extension says, otherwise the message to show."""
    if extension in OFFICE_TYPES or extension in OPENDOCUMENT_TYPES:
        return check_zip_document(uploaded_file, extension)

    if extension == RTF_TYPE:
        if read_start(uploaded_file, 5) != RTF_START:
            return "That file isn't a real RTF document."
        return None

    # Plain text (.txt, .md, .csv): real text never contains a "zero" byte; programs, images and zips always do.
    uploaded_file.seek(0)
    content = uploaded_file.read()
    uploaded_file.seek(0)
    if ZERO_BYTE in content:
        return "That file isn't plain text."
    return None


def check_zip_document(uploaded_file, extension):
    """
    .docx/.xlsx/.pptx and .odt/.ods/.odp are zip files on the inside. A plain zip renamed to .docx must NOT get through,
    and neither may a document carrying macros. Only the LIST of names inside is read (plus one tiny entry for
    OpenDocument), never the whole contents, so a "zip bomb" can't fill up the server.
    """
    label = extension[1:].upper()
    try:
        uploaded_file.seek(0)
        with zipfile.ZipFile(uploaded_file) as archive:
            names = archive.namelist()

            if extension in OFFICE_TYPES:
                # A real Office file has a contents list + its main part (e.g. word/document.xml for Word)
                if "[Content_Types].xml" not in names or OFFICE_TYPES[extension] not in names:
                    return f"That file isn't a real {label} document."
                for name in names:
                    if name.lower().endswith("vbaproject.bin"):   # where Office keeps macros
                        return "That document contains macros, which can't be saved. Save it without macros and try again."

            else:
                # A real OpenDocument file has a tiny "mimetype" entry naming its kind
                if "mimetype" not in names or archive.getinfo("mimetype").file_size > 100:
                    return f"That file isn't a real {label} document."
                if archive.read("mimetype").strip() != OPENDOCUMENT_TYPES[extension]:
                    return f"That file isn't a real {label} document."
                for name in names:
                    if name.startswith("Basic/") or name.startswith("Scripts/"):   # where OpenDocument keeps macros
                        return "That document contains macros, which can't be saved. Save it without macros and try again."
    except (zipfile.BadZipFile, KeyError, OSError):
        return f"That file isn't a real {label} document."
    finally:
        uploaded_file.seek(0)   # back to the start so Django saves the whole file
    return None


def read_start(uploaded_file, count):
    """The first `count` bytes of the file, then back to the start."""
    uploaded_file.seek(0)
    start_bytes = uploaded_file.read(count)
    uploaded_file.seek(0)
    return start_bytes


def read_image_format(uploaded_file):
    """Asks Pillow what kind of image this really is ("JPEG", "PNG", ...). None if it isn't an image Pillow can read,
    "TOO_LARGE" if its width x height is over MAX_IMAGE_PIXELS (K2)."""
    try:
        uploaded_file.seek(0)
        with Image.open(uploaded_file) as image:
            image.verify()          # checks the file is a complete, valid image (doesn't decode every pixel)
            image_format = image.format
            width, height = image.size   # read from the file's header, so this costs nothing
            if width * height > MAX_IMAGE_PIXELS:
                image_format = "TOO_LARGE"
    except (UnidentifiedImageError, OSError, SyntaxError, ValueError, Image.DecompressionBombError):
        # not an image / broken / absurdly large dimensions (a "decompression bomb" made to eat the server's memory)
        image_format = None
    uploaded_file.seek(0)           # back to the start so Django saves the whole file
    return image_format


# ═══════════════════════════════════════════════════════════════
#  2. Unguessable stored names (called from upload_to in models.py)
# ═══════════════════════════════════════════════════════════════

def stored_image_name(user_id, filename):
    # e.g. products/7/images/3f2b9c...e1.png  (uuid4 = 122 random bits: impossible to guess)
    return f"products/{user_id}/images/{uuid.uuid4().hex}{file_extension(filename)}"


def stored_pattern_name(user_id, filename):
    return f"products/{user_id}/patterns/{uuid.uuid4().hex}{file_extension(filename)}"


def stored_thumbnail_name(user_id, filename):
    return f"products/{user_id}/thumbs/{uuid.uuid4().hex}{file_extension(filename)}"   # K2


def stored_logo_name(user_id, filename):
    # DATA-4: the business logo, e.g. logos/7/3f2b9c...e1.webp
    return f"logos/{user_id}/{uuid.uuid4().hex}{file_extension(filename)}"


def file_extension(name):
    """".png" from "something.PNG"; "" if there's none."""
    return os.path.splitext(name)[1].lower()


# ═══════════════════════════════════════════════════════════════
#  3. Private addresses (what the API hands out)
# ═══════════════════════════════════════════════════════════════

def fingerprint(stored_name):
    """
    12 characters that change whenever the stored file changes (a new photo = a new random name = a new fingerprint).
    It's part of the address so the app's photo cache knows to download the new photo instead of showing the old one.
    """
    return hashlib.sha256(stored_name.encode("utf-8")).hexdigest()[:12]


def product_image_address(product):
    """/api/files/product-image/12/3f9a1c2b7d4e.webp, or None when the product has no photo.
    Ends in the real extension: the app's photo cache picks the image type from it."""
    if not product.image:
        return None
    name = product.image.name
    return f"/api/files/product-image/{product.id}/{fingerprint(name)}{file_extension(name)}"


def product_thumbnail_address(product):
    """K2: /api/files/product-thumb/12/....webp, or None when there's no thumbnail (no photo, or an old photo not
    processed yet: the app then falls back to the full photo)."""
    if not product.thumbnail:
        return None
    name = product.thumbnail.name
    return f"/api/files/product-thumb/{product.id}/{fingerprint(name)}{file_extension(name)}"


def pattern_file_address(pattern):
    """/api/files/pattern/7/9b1e04c3aa21.pdf, or None for a link pattern."""
    if not pattern.file:
        return None
    name = pattern.file.name
    return f"/api/files/pattern/{pattern.id}/{fingerprint(name)}{file_extension(name)}"


def logo_address(profile):
    """DATA-4: /api/files/logo/3f9a1c2b7d4e.webp, or None when there's no logo. No id in it: you can only ever
    download your OWN logo (the login token says whose)."""
    if not profile.logo:
        return None
    name = profile.logo.name
    return f"/api/files/logo/{fingerprint(name)}{file_extension(name)}"


def content_type_for(stored_name):
    """(content type, download?) for serving a stored file. Unknown types are always a plain download."""
    content_type = CONTENT_TYPES.get(file_extension(stored_name))
    if content_type is None:
        return "application/octet-stream", True
    return content_type, False


# ═══════════════════════════════════════════════════════════════
#  4. Deleting files with their rows
# ═══════════════════════════════════════════════════════════════

def delete_product_files(product):
    """
    Deletes a product's photo and all its pattern files from storage. Call it BEFORE deleting the product:
    deleting the database row on its own leaves the files behind forever (Django doesn't remove files by itself).
    """
    if product.image:
        product.image.delete(save=False)
    if product.thumbnail:                     # K2
        product.thumbnail.delete(save=False)
    for pattern in product.patterns.all():
        if pattern.file:
            pattern.file.delete(save=False)


# ═══════════════════════════════════════════════════════════════
#  5. K2: the 1 GB storage quota
# ═══════════════════════════════════════════════════════════════

def storage_used_bytes(user):
    """
    How many bytes of storage this user's files take: photos + thumbnails + pattern files.
    The sizes are saved on the rows when a file is stored, so this is one quick sum (no looking at files).
    """
    from inventory.models import BusinessProfile, PatternFile, Product   # imported here: models.py imports this file at startup

    photo_totals = Product.objects.filter(user=user).aggregate(images=Sum("image_bytes"), thumbs=Sum("thumbnail_bytes"))
    pattern_totals = PatternFile.objects.filter(product__user=user).aggregate(files=Sum("file_bytes"))
    logo_total = BusinessProfile.objects.filter(user=user).aggregate(logo=Sum("logo_bytes"))   # DATA-4
    # Sum() gives None when there are no rows, so "or 0"
    return ((photo_totals["images"] or 0) + (photo_totals["thumbs"] or 0) + (pattern_totals["files"] or 0)
            + (logo_total["logo"] or 0))


def quota_error(user, new_bytes, freed_bytes=0):
    """
    None if storing new_bytes more fits in the 1 GB, otherwise the message to show.
    freed_bytes = what's being replaced (e.g. the old photo when uploading a new one), since that space comes back.
    """
    used = storage_used_bytes(user)
    if used - freed_bytes + new_bytes <= STORAGE_QUOTA_BYTES:
        return None
    used_mb = round(used / (1024 * 1024))
    return (f"Your storage is full ({used_mb} MB of 1 GB used). "
            "Delete some photos or pattern files to make room.")
