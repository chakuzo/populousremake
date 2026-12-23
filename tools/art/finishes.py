"""Surface response shared by editable costumes and portable glTF exports."""

# These numbers travel in the whole part of U for vertex-painted pieces.
# The two external UV studies continue to use ordinary texture coordinates.
# Match the finish IDs in SunMaterials.hlsl.
FABRIC, SKIN, GOLD, JADE, HAIR, FEATHER, EYE, CARVING, HIDE = range(1,10)
FINISH = {name:finish for finish,names in [
    (SKIN,('Skin','Cheek')), (GOLD,('Honey','Metal','OchreLight')),
    (CARVING,('Carving','Ochre')), (JADE,('Jade','Sea')),
    (HAIR,('Horsehair','Chestnut','Snow')), (FEATHER,('Plume','Tip')),
    (HIDE,('Hide','Bark','Sole','Brown','Burnt'))] for name in names}
ROUGHNESS = {FABRIC:.80,SKIN:.51,GOLD:.32,JADE:.19,HAIR:.44,FEATHER:.59,EYE:.14,
             CARVING:.46,HIDE:.68}

NAMES=('Albedo','Cloth','Skin','Gold','Stone','Hair','Feather','Eyes','Carved gold','Leather')
METALNESS={GOLD:.58,CARVING:.29}
