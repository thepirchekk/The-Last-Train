"""Compatibility entry point for the detailed cab. Coordinates and output FBX stay unchanged.
Usage: blender -b --python cab_console.py -- <Unity art folder> <preview.png or preview folder>.
"""
import os
import runpy
import shutil
import sys
args = sys.argv[sys.argv.index('--') + 1:]
folder, preview = args[:2]
image_path = preview if preview.lower().endswith('.png') else None
preview_folder = os.path.dirname(os.path.abspath(preview)) if image_path else preview
sys.argv = [__file__, '--', folder, preview_folder]
runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'cab_premium.py'), run_name='__main__')
if image_path:
    generated = os.path.join(preview_folder, 'driver.png')
    if os.path.abspath(generated) != os.path.abspath(image_path):
        shutil.copy2(generated, image_path)
