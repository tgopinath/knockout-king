import bpy, os, math
ROOT=os.path.abspath(os.path.join(os.path.dirname(__file__),".."))
bpy.ops.wm.read_factory_settings(use_empty=True)
names=["KK_SwingHammer","KK_Spinner","KK_RotatingDisc","KK_Bumper","KK_BouncePad","KK_FallingTile"]
img=bpy.data.images.load(os.path.join(ROOT,"Assets/Art/Textures/KK_Palette.png"))
x=-2
for n in names:
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT,"Assets/Art/Props/Obstacles",n+".fbx"))
    new=[o for o in bpy.data.objects if o not in before]
    roots=[o for o in new if o.parent is None]
    for o in roots: o.location.x+=x
    for o in new:
        if o.type=="MESH":
            for m in o.data.materials:
                m.use_nodes=True; nt=m.node_tree; [nt.nodes.remove(k) for k in list(nt.nodes) if k.type=="TEX_IMAGE"]; t=nt.nodes.new("ShaderNodeTexImage"); t.image=img; t.interpolation="Closest"; nt.nodes.active=t
                nt.links.new(t.outputs["Color"],nt.nodes["Principled BSDF"].inputs["Base Color"])
    x+=9 if n in ("KK_Spinner","KK_SwingHammer") else 7
bpy.ops.mesh.primitive_plane_add(size=200,location=(20,0,0))
s=bpy.context.scene; s.render.engine="BLENDER_WORKBENCH"; s.display.shading.color_type="TEXTURE"; s.display.shading.light="STUDIO"
s.display.shading.show_shadows=True; s.render.resolution_x=1600; s.render.resolution_y=600
bpy.ops.object.camera_add(location=(21,-40,16),rotation=(math.radians(70),0,0)); s.camera=bpy.context.active_object; s.camera.data.lens=28
s.render.filepath=os.path.join(ROOT,"Documentation/Screenshots/obstacles_blender.png"); bpy.ops.render.render(write_still=True)
