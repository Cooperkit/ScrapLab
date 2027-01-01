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
    if not recipe or tostring( recipe.itemId ) ~= scrapLabMetal or
       recipe.quantity ~= 10 or recipe.extras then return end
    local inputs = recipe.ingredientList
    if inputs and #inputs == 1 and inputs[1].quantity == 1 then
        local head = tostring( inputs[1].itemId )
        if scrapLabHeads[head] and recipe.scrapLabHead == head then return head end
    end
end

local function scrapLabSelectedHead( self, index, data )
    if tostring( data.itemId ) ~= scrapLabMetal or self.crafter.recipeSets ~= CraftbotRecipeSets then return end
    -- The grid and button can return different subsets of the same row.
    -- Empty ingredient tables and missing itemIds carry no selection.
    local inputs = data.ingredientList
    if type( inputs ) == "table" then
        local first = inputs[1] or inputs[0]
        if type( first ) == "table" then
            local head = tostring( first.itemId )
            if scrapLabHeads[head] then return head end
        end
    end
    local tagged = tostring( data.scrapLabHead )
    if scrapLabHeads[tagged] then return tagged end
    -- Some grid events pass just the output and the zero-based grid slot.
    -- Walk the same sets as cl_updateRecipeGrid, including any added mods.
    if type( index ) ~= "number" or index < 0 or index % 1 ~= 0 then return end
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

local function scrapLabRequestRecycling( self, index, data )
    if tostring( data.itemId ) ~= scrapLabMetal or self.crafter.recipeSets ~= CraftbotRecipeSets then return false end
    if RecipeManager.Cl_IsUnlocked( scrapLabMetal ) then
        local head = scrapLabSelectedHead( self, index, data ) or self.cl.scrapLabChosenHead
        self.network:sendToServer( "sv_n_craft", { itemId = scrapLabMetal, scrapLabHead = head } )
    end
    return true
end

-- With neither row metadata nor a usable slot, only a single available
-- head type is unambiguous. Use the same inputs as the native charge.
local function scrapLabHasHead( containers, player, id )
    if sm.container.canSpend( player:getInventory(), id, 1 ) then return true end
    for _, container in ipairs( containers ) do
        local target = container
        if type( container ) == "Shape" then target = GetPipeGraphObjectContainer( container ) end
        if target and sm.container.canSpend( target, id, 1 ) then return true end
    end
    return false
end

local function scrapLabRecycleRecipe( self, params, player )
    if self.crafter.recipeSets ~= CraftbotRecipeSets or not player then return end
    local head = params.scrapLabHead
    if head ~= nil and not scrapLabHeads[head] then return end
    local inputs, available
    if not head then
        local graph = ScrapLabPipeGraph or sm.pipeGraph
        inputs = graph.getInputContainers( self.shape )
    end
    for _, row in ipairs( g_craftingRecipeSets.craftbot_rewards.recipesByIndex ) do
        local id = scrapLabRecipeHead( row )
        if id then
            if id == head then return row end
            if not head and scrapLabHasHead( inputs, player, row.ingredientList[1].itemId ) then
                if available then
                    self.network:sendToClient( player, "cl_n_onMessage",
                        "Multiple Totebot heads available. Clear the filter and select the head recipe again." )
                    return
                end
                available = row
            end
        end
    end
    if not available then
        self.network:sendToClient( player, "cl_n_onMessage", "No matching Totebot head available for recycling." )
    end
    return available
end
-- END SCRAPLAB TOTEBOT RECYCLING
