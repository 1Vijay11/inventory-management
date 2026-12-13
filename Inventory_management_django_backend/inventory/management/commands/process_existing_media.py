"""
K2: python manage.py process_existing_media   [--dry-run]

Runs files uploaded BEFORE K2 through the same compression as new uploads:
  - product photos without a thumbnail → 1600 px WebP + 400 px thumbnail (GPS/metadata removed), sizes saved
  - pattern files with no saved size   → images become 2400 px WebP, PDFs get the lossless tidy, size saved
The old file is deleted once the new one is saved. Files that can't be read are left alone and listed.

Safe to run again: anything already processed is skipped. --dry-run only counts, it changes nothing.
"""
import os

from django.core.files.base import File
from django.core.management.base import BaseCommand
from django.db.models import Q

from inventory.media_processing import process_pattern_file, process_product_photo
from inventory.files import IMAGE_EXTENSIONS, read_image_format
from inventory.models import PatternFile, Product


class Command(BaseCommand):
    help = "Compresses photos and pattern files that were uploaded before K2 (and records their sizes)."

    def add_arguments(self, parser):
        parser.add_argument("--dry-run", action="store_true", help="Only count what would be processed.")

    def handle(self, *args, **options):
        dry_run = options["dry_run"]
        done = 0
        skipped = []

        # ── 1. Product photos that have no thumbnail yet ──
        # (an empty file field can be stored as "" or as NULL, so both count as "no file")
        has_photo = ~Q(image="") & Q(image__isnull=False)
        no_thumbnail = Q(thumbnail="") | Q(thumbnail__isnull=True)
        for product in Product.objects.filter(has_photo & no_thumbnail):
            if dry_run:
                done += 1
                continue
            try:
                with product.image.open("rb") as stored:
                    upload = File(stored, name=os.path.basename(product.image.name))
                    if read_image_format(upload) is None:
                        skipped.append(f"product {product.id}: not a readable image")
                        continue
                    full_photo, thumbnail = process_product_photo(upload)
                old_name = product.image.name
                product.image = full_photo
                product.thumbnail = thumbnail
                product.image_bytes = full_photo.size
                product.thumbnail_bytes = thumbnail.size
                # Review fix (2026-12-12): photo columns only. Each photo takes a second or two, and the product was read
                # before that: a full save would undo any sale / edit made in between (stock, price, name...).
                product.save(update_fields=["image", "thumbnail", "image_bytes", "thumbnail_bytes"])
                product.image.storage.delete(old_name)   # the original, now replaced
                done += 1
            except Exception as error:
                skipped.append(f"product {product.id}: {error}")

        # ── 2. Pattern files with no saved size yet ──
        for pattern in PatternFile.objects.exclude(file="").exclude(file__isnull=True).filter(file_bytes=0):
            if dry_run:
                done += 1
                continue
            try:
                with pattern.file.open("rb") as stored:
                    first_bytes = stored.read(4)
                    stored.seek(0)
                    image_format = read_image_format(File(stored))
                    stored.seek(0)
                    if first_bytes == b"%PDF":
                        name = "upload.pdf"
                    elif image_format in IMAGE_EXTENSIONS:
                        name = "upload" + IMAGE_EXTENSIONS[image_format]   # the REAL type's extension (.jpeg files too)
                    else:
                        # a document (Word, text...) or an old type: keep it exactly as it is, just record its size
                        pattern.file_bytes = pattern.file.size
                        pattern.save(update_fields=["file_bytes"])
                        skipped.append(f"pattern {pattern.id}: kept as is (not a PDF or image), size recorded")
                        continue
                    new_file = process_pattern_file(File(stored, name=name))
                old_name = pattern.file.name
                pattern.file = new_file
                pattern.file_bytes = new_file.size
                pattern.save(update_fields=["file", "file_bytes"])   # review fix: only what changed
                pattern.file.storage.delete(old_name)
                done += 1
            except Exception as error:
                skipped.append(f"pattern {pattern.id}: {error}")

        word = "would be processed" if dry_run else "processed"
        self.stdout.write(f"{done} file(s) {word}.")
        for line in skipped:
            self.stdout.write(f"  skipped: {line}")
        self.stdout.write(self.style.SUCCESS("Done."))
