-- SCRAPLAB BETTER CRAFTING: Totebot recycling
-- The stock output-keyed lookup collapses recipes for identical blocks.
-- Preserve the selected input and let the server supply the entire recipe.
local scrapLabMetal = tostring( ITEMS.blk_scrapmetal )
local scrapLabHeads = {
    [tostring( ITEMS.obj_interactive_robotbasshead )] = true,
    [tostring( ITEMS.obj_interactive_robotdrumhead )] = true,
    [tostring( ITEMS.obj_interactive_robotsynthhead )] = true,
    [tostring( ITEMS.obj_interactive_robotbliphead01 )] = true
}

local function scrapLabRecipeHead( recipe )
    if not recipe or recipe.itemId ~= scrapLabMetal then return end
    local inputs = recipe.ingredientList
    if inputs and #inputs == 1 and inputs[1].quantity == 1 then
        local head = tostring( inputs[1].itemId )
        if scrapLabHeads[head] then return head end
    end
end

local function scrapLabSelectedHead( self, index, data )
    if data.itemId ~= scrapLabMetal or self.crafter.recipeSets ~= CraftbotRecipeSets then return end
    -- Prefer the row itself, including in a filtered or reordered grid.
    if type( data.ingredientList ) == "table" and data.ingredientList[1] then
        return tostring( data.ingredientList[1].itemId )
    end
    if data.scrapLabHead then return tostring( data.scrapLabHead ) end
    -- Some grid events pass just the output and the zero-based grid slot.
    -- Walk the same sets as cl_updateRecipeGrid, including any added mods.
    if type( index ) ~= "number" or index < 0 then return end
    local slot = index + 1
    for _, set in ipairs( CraftbotRecipeSets ) do
        local rows = g_craftingRecipeSets[set.name].recipesByIndex
        if slot <= #rows then
            if set.name == "craftbot_rewards" then return scrapLabRecipeHead( rows[slot] ) end
            return
        end
        slot = slot - #rows
    end
end

local function scrapLabRecycleRecipe( self, head )
    if self.crafter.recipeSets ~= CraftbotRecipeSets or not scrapLabHeads[head] then return end
    for _, row in ipairs( g_craftingRecipeSets.craftbot_rewards.recipesByIndex ) do
        if scrapLabRecipeHead( row ) == head and row.quantity == 5 and not row.extras then return row end
    end
end
-- END SCRAPLAB TOTEBOT RECYCLING
