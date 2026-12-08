package com.smartfactory.mes;

import org.springframework.data.jpa.repository.JpaRepository;

public interface InventoryRepository extends JpaRepository<Inventory, Inventory.Key> {
}
