-- Each view uses matching character, attachment and pouch animations.
-- FP cradles the bottom at the right. TP holds the two side seams.
ScrapLabTreeSaplingVisual = ScrapLabTreeSaplingVisual or {}

-- Like the vanilla soil bag, use hidden ShapeRenderable proxies for the
-- planting effect. Never spend, collect or save one of these UUIDs.
ScrapLabTreeSaplingVisual.roots = {
	small = sm.uuid.new( "ce461d6e-8be3-4d5d-8bb4-f0bad2fa19bf" ),
	medium = sm.uuid.new( "bab9c80f-17c1-459a-ae84-ef3b8215918c" ),
	pine = sm.uuid.new( "4f418f91-959d-430c-9843-731ed37dae98" ),
	large = sm.uuid.new( "234c4e8b-b92c-4101-a6cd-01f9fc93107f" ),
}

local root = "$SURVIVAL_DATA/Character/Char_Tools/ScrapLab/Grove/"
local views = {}
for species, name in pairs( { small = "Small", medium = "Medium", pine = "Pine", large = "Large" } ) do
	views[species] = {
		tp = {
			"$SURVIVAL_DATA/Character/Char_Male/Animations/char_male_tp_bucket.rend",
			"$SURVIVAL_DATA/Character/Char_bucket/char_bucket_tp_animlist.rend",
			root .. name .. "Tp.rend"
		},
		fp = {
			"$SURVIVAL_DATA/Character/Char_Male/Animations/char_male_fp_soilbag.rend",
			"$SURVIVAL_DATA/Character/Char_Tools/Char_soilbag/char_soilbag_fp.rend",
			root .. name .. "Fp.rend"
		}
	}
end

function ScrapLabTreeSaplingVisual.preload()
	for _, view in pairs( views ) do
		sm.tool.preloadRenderables( view.tp )
		sm.tool.preloadRenderables( view.fp )
	end
end

ScrapLabTreeSaplingVisual.colors = {
	small = sm.color.new( 0x7eed56ff ),
	medium = sm.color.new( 0xe2db13ff ),
	pine = sm.color.new( 0x3f8f54ff ),
	large = sm.color.new( 0xdf7f00ff ),
}

function ScrapLabTreeSaplingVisual.apply( tool, color, species )
	local view = views[species]
	tool:setTpRenderables( view.tp )
	tool:setTpColor( color )
	if tool:isLocal() then
		tool:setFpRenderables( view.fp )
		tool:setFpColor( color )
	end
end
